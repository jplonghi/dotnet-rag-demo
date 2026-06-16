using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using OllamaSharp;
using RagDemo;

// ─────────────────────────────────────────────────────────────────────────────
//  RAG (Retrieval-Augmented Generation) demo — C#, .NET 10, Ollama + MongoDB
//
//  The whole idea in one sentence:
//    Instead of hoping the LLM "knows" the answer, we (1) find the most relevant
//    snippets of OUR data using vector similarity, then (2) paste them into the
//    prompt so the model answers from facts we control.
//
//  Pipeline:                         this demo's tools
//    ┌─ INGEST (once) ───────────────────────────────────────────────┐
//    │  text chunks ─► embedding model ─► vectors ─► vector store     │  Ollama (nomic-embed-text) + MongoDB
//    └────────────────────────────────────────────────────────────────┘
//    ┌─ QUERY (per question) ────────────────────────────────────────┐
//    │  question ─► embed ─► vector search (top-K) ─► stuff into      │
//    │  prompt ─► chat model ─► grounded answer                       │  Ollama (llama3.2)
//    └───────────────────────────────────────────────────────────────┘
// ─────────────────────────────────────────────────────────────────────────────

var cfg = AppConfig.Load(args);

Console.WriteLine("=== .NET RAG + Vector Store demo ===");
Console.WriteLine($"  Vector store : {cfg.Provider}");
Console.WriteLine($"  Embeddings   : Ollama '{cfg.EmbeddingModel}'  ({KnowledgeChunk.EmbeddingDimensions} dims expected)");
Console.WriteLine($"  Chat model   : Ollama '{cfg.ChatModel}'");
Console.WriteLine($"  Retrieve top : {cfg.TopK} chunks per question");
Console.WriteLine();

// ── STEP 1. Wire up the AI models ────────────────────────────────────────────
// OllamaSharp's OllamaApiClient implements the Microsoft.Extensions.AI abstractions:
//   IEmbeddingGenerator<string, Embedding<float>>  (turn text into vectors)
//   IChatClient                                     (chat completion)
// Coding against these interfaces means you could swap Ollama for OpenAI/Azure/etc.
// without touching the RAG logic below.
var ollamaUri = new Uri(cfg.OllamaEndpoint);
IEmbeddingGenerator<string, Embedding<float>> embedder = new OllamaApiClient(ollamaUri, cfg.EmbeddingModel);
IChatClient chat = new OllamaApiClient(ollamaUri, cfg.ChatModel);

// Fail fast with a friendly message if Ollama isn't reachable / model isn't pulled.
ReadOnlyMemory<float> probe;
try
{
    probe = await embedder.GenerateVectorAsync("connection test");
}
catch (Exception ex)
{
    Console.Error.WriteLine($"\n✗ Could not generate an embedding via Ollama at {cfg.OllamaEndpoint}.");
    Console.Error.WriteLine($"  {ex.Message}");
    Console.Error.WriteLine( "  Fix: make sure Ollama is running ('ollama serve') and the models are pulled:");
    Console.Error.WriteLine($"       ollama pull {cfg.EmbeddingModel}");
    Console.Error.WriteLine($"       ollama pull {cfg.ChatModel}");
    return 1;
}

// Catch the classic "dimensions don't match the model" mistake early.
if (probe.Length != KnowledgeChunk.EmbeddingDimensions)
{
    Console.Error.WriteLine(
        $"\n✗ Model '{cfg.EmbeddingModel}' returns {probe.Length}-dim vectors, but the data model is " +
        $"configured for {KnowledgeChunk.EmbeddingDimensions}. Either use a {KnowledgeChunk.EmbeddingDimensions}-dim model " +
        $"(nomic-embed-text) or change KnowledgeChunk.EmbeddingDimensions to {probe.Length} and re-ingest.");
    return 1;
}
Console.WriteLine($"✓ Ollama reachable. Embedding dimension = {probe.Length}.\n");

// ── STEP 2. Open the vector store + collection ───────────────────────────────
// 'collection' is the provider-agnostic handle for CRUD + vector search.
var bundle = VectorStores.Create(cfg);
VectorStoreCollection<string, KnowledgeChunk> collection =
    bundle.Store.GetCollection<string, KnowledgeChunk>(cfg.CollectionName);

if (cfg.Reset)
{
    Console.WriteLine("Resetting collection (--reset)…");
    await collection.EnsureCollectionDeletedAsync();
}

// Creates the collection AND its vector index from the [VectorStoreVector] attribute
// (768 dims, cosine similarity) if they don't already exist.
await collection.EnsureCollectionExistsAsync();

// ── STEP 3. Ingest: embed each chunk and upsert it ───────────────────────────
// We skip this if the data is already there (upsert is keyed by Id, so it's safe to re-run).
bool alreadyIngested = await collection.GetAsync(SampleKnowledge.Chunks[0].Id) is not null;
if (alreadyIngested)
{
    Console.WriteLine("✓ Knowledge base already ingested — skipping (use --reset to rebuild).\n");
}
else
{
    Console.WriteLine($"Ingesting {SampleKnowledge.Chunks.Count} chunks (embedding each with Ollama)…");
    var records = new List<KnowledgeChunk>();
    foreach (var doc in SampleKnowledge.Chunks)
    {
        // The core "vectorize my data" step: text -> embedding vector.
        ReadOnlyMemory<float> vector = await embedder.GenerateVectorAsync(doc.Text);
        records.Add(new KnowledgeChunk { Id = doc.Id, Source = doc.Source, Text = doc.Text, Embedding = vector });
        Console.WriteLine($"  • {doc.Id,-14} embedded ({vector.Length} dims)");
    }

    await collection.UpsertAsync(records);
    Console.WriteLine("✓ Upserted all chunks into the vector store.");

    // MongoDB indexes vectors asynchronously: the search engine (mongot) runs separately from
    // the database (mongod). For a brand-new collection two things must settle before search works:
    //   1) the vector index must exist and be queryable, and
    //   2) mongot must finish indexing the documents we just upserted (eventual consistency).
    // (The in-memory store is synchronous, so it needs neither wait.)
    if (bundle.RequiresAtlasSearch && bundle.MongoDatabase is not null)
    {
        Console.Write("Waiting for the MongoDB vector search index to come online… ");
        await MongoSearchIndex.WaitUntilQueryableAsync(bundle.MongoDatabase, cfg.CollectionName, TimeSpan.FromMinutes(2));

        // Poll a probe search (the first chunk's own vector should match itself) until results appear.
        var probeEmbedding = records[0].Embedding;
        var deadline = DateTime.UtcNow + TimeSpan.FromMinutes(1);
        while (DateTime.UtcNow < deadline)
        {
            int found = 0;
            await foreach (var _ in collection.SearchAsync(probeEmbedding, top: 1)) found++;
            if (found > 0) break;
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
        Console.WriteLine("ready.");
    }
    Console.WriteLine();
}

// ── STEP 4. Ask questions (the "R" + "G" of RAG) ─────────────────────────────
Console.WriteLine("Ask me anything about the (fictional) Aurora R1 robot. Try for example:");
Console.WriteLine("  • What's the warranty and can I extend it?");
Console.WriteLine("  • How long does the battery last and when does it recharge?");
Console.WriteLine("  • Can the robot climb stairs?");
Console.WriteLine("  • What's the return window?");
Console.WriteLine("Type 'exit' to quit.\n");

while (true)
{
    Console.Write("you> ");
    var question = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(question)) continue;
    if (question.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase)) break;

    // 4a. RETRIEVE — embed the question and find the nearest chunks by cosine similarity.
    ReadOnlyMemory<float> queryVector = await embedder.GenerateVectorAsync(question);

    var hits = new List<VectorSearchResult<KnowledgeChunk>>();
    await foreach (var hit in collection.SearchAsync(queryVector, top: cfg.TopK))
        hits.Add(hit);

    if (hits.Count == 0)
    {
        Console.WriteLine("  (no chunks found — is the index built and populated?)\n");
        continue;
    }

    Console.WriteLine($"\n  📚 Retrieved top {hits.Count} chunks (higher score = closer match):");
    foreach (var h in hits)
        Console.WriteLine($"     [{h.Score:F3}] {h.Record.Id}  ({h.Record.Source})");

    // 4b. AUGMENT — build a prompt that contains ONLY the retrieved facts as context.
    var context = string.Join("\n\n", hits.Select((h, i) =>
        $"[{i + 1}] (source: {h.Record.Source})\n{h.Record.Text}"));

    var messages = new List<ChatMessage>
    {
        new(ChatRole.System,
            "You are a support assistant for the Aurora R1 robot. " +
            "Answer the user's question using ONLY the facts in the CONTEXT below. " +
            "If the answer is not in the context, say you don't have that information. " +
            "Be concise and cite the snippets you used like [1], [2]."),
        new(ChatRole.User, $"CONTEXT:\n{context}\n\nQUESTION: {question}"),
    };

    // 4c. GENERATE — stream the grounded answer from the chat model.
    Console.Write("\n  🤖 ");
    await foreach (var update in chat.GetStreamingResponseAsync(messages))
        Console.Write(update.Text);
    Console.WriteLine("\n");
}

Console.WriteLine("Bye!");
return 0;
