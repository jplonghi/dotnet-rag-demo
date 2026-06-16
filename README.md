# RAG + Vector Storage — C# learning demo

A small, heavily-commented console app that teaches **vector storage** and **Retrieval-Augmented
Generation (RAG)** using the *current* .NET approach (June 2026):

| Concern | Library | Why it's the "latest" approach |
| --- | --- | --- |
| Vector DB abstraction | **Microsoft.Extensions.VectorData** | One model + one API; swap the backing store with a single line |
| AI models (embeddings + chat) | **Microsoft.Extensions.AI** (`IEmbeddingGenerator`, `IChatClient`) | Provider-agnostic; works with Ollama, OpenAI, Azure, … |
| Local models | **Ollama** via **OllamaSharp** | Runs entirely on your Mac, no API keys |
| Vector store | **MongoDB Atlas Local** (`$vectorSearch`) or **in-memory** | Real persistent ANN index, or zero-setup |

Everything runs **100% locally** — no cloud account, no API keys.

---

## What RAG is (the one-paragraph version)

An LLM only knows what it saw in training. RAG fixes that: you turn your own documents into
**embeddings** (vectors that capture meaning), store them in a **vector store**, and at query time you
(1) embed the user's question, (2) find the most *similar* stored chunks (vector search), and
(3) paste those chunks into the prompt so the model answers from **your** facts. This grounds answers
and stops hallucination — the demo proves it by answering questions about a **fictional** robot the
model has never heard of, and by saying *"I don't have that information"* when you ask something the
knowledge base doesn't cover.

```
INGEST (once):   text chunks ─► embedding model ─► vectors ─► vector store
QUERY (each Q):  question ─► embed ─► vector search (top-K) ─► stuff into prompt ─► chat model ─► answer
```

---

## Prerequisites

- **.NET 10 SDK** (`dotnet --version` → 10.x)
- **Ollama** running, with two models pulled:
  ```bash
  ollama pull nomic-embed-text   # embeddings, 768 dimensions
  ollama pull llama3.2           # chat / answer generation
  ```
- For the MongoDB path: **Docker** + the **Atlas CLI** (see below). *(Skip if you only use `--provider inmemory`.)*

---

## Quick start

### Option A — in-memory (zero setup, great for a first run)

No database needed. Run:
```bash
cd RagDemo
dotnet run -- --provider inmemory
```

### Option B — MongoDB with real vector search

`$vectorSearch` needs MongoDB's search engine (*mongot*). The reliable way to run it locally is the
**Atlas CLI**, which orchestrates the `mongod`↔`mongot` pair correctly:

```bash
brew install mongodb-atlas-cli          # one-time
atlas deployments setup ragdemo --type local --force
```

The command prints a **connection string with a port**, e.g. `mongodb://localhost:32768/?directConnection=true`.
> ⚠️ The Atlas CLI picks the port (often `32768`). If yours differs, update it in one of two places:
> - `RagDemo/appsettings.json` → `Mongo:ConnectionString`, **or**
> - an env var: `export RAG_Mongo__ConnectionString="mongodb://localhost:<port>/?directConnection=true"`
>
> Find the port any time with `docker ps` (look for the `->27017/tcp` mapping) or `atlas deployments list`.

Then run (MongoDB is the default provider):
```bash
cd RagDemo
dotnet run -- --reset        # --reset ingests the knowledge base from scratch
```

Subsequent runs can drop `--reset` (the data persists in MongoDB):
```bash
dotnet run
```

Ask questions like:
- *What's the warranty and can I extend it?*
- *How long does the battery last and when does it recharge?*
- *Can the Aurora R1 climb stairs?*
- *Who is the CEO of Northwind Robotics?* ← not in the KB → it correctly declines

---

## How the code is laid out

| File | What it teaches |
| --- | --- |
| `Program.cs` | The whole RAG pipeline, top-to-bottom, with `STEP 1..4` comments |
| `KnowledgeChunk.cs` | The data model + `[VectorStoreKey/Data/Vector]` attributes (define once, any DB) |
| `SampleKnowledge.cs` | The fictional knowledge base (12 chunks about the "Aurora R1" robot) |
| `VectorStores.cs` | The one place the backend is chosen — `MongoVectorStore` vs `InMemoryVectorStore` |
| `MongoSearchIndex.cs` | Waits for MongoDB's async vector index to come online (and the friendly error if search isn't enabled) |
| `AppConfig.cs` | Settings from `appsettings.json` + `RAG_*` env vars + `--provider/--reset` flags |

### Things worth understanding (and the gotchas they encode)

- **Embedding dimensions must match the model.** `nomic-embed-text` → 768. The model name lives in
  `appsettings.json`; the dimension lives in `KnowledgeChunk.EmbeddingDimensions`. Change one, change both.
- **Manual vs automatic embeddings.** This demo generates embeddings *manually* (`GenerateVectorAsync`)
  so you can *see* the step. MEVD also supports *automatic* generation (declare the vector property as
  `string` and register an `IEmbeddingGenerator` on the store) — see comments in `KnowledgeChunk.cs`.
- **Vector search is eventually consistent on MongoDB.** After you upsert, *mongot* indexes the new docs
  asynchronously — a brand-new collection returns 0 results for a second or two. `Program.cs` polls a
  probe search until the data is actually searchable. (The in-memory store is synchronous, so it doesn't.)
- **Similarity score** (printed per result) is cosine similarity: higher = closer in meaning.

---

## Switching models / databases

```bash
# Different chat model (must be pulled in Ollama):
RAG_Ollama__ChatModel=llama3.1:8b dotnet run

# Different embedding model — REMEMBER to update KnowledgeChunk.EmbeddingDimensions and --reset:
#   all-minilm -> 384, mxbai-embed-large -> 1024
RAG_Ollama__EmbeddingModel=all-minilm dotnet run -- --reset

# Force in-memory regardless of appsettings:
dotnet run -- --provider inmemory
```

Because everything is written against `Microsoft.Extensions.VectorData` and `Microsoft.Extensions.AI`,
pointing this at Qdrant / Postgres / Azure AI Search, or at OpenAI instead of Ollama, is a small,
localized change — the RAG logic in `Program.cs` doesn't move.

---

## Troubleshooting

| Symptom | Cause / fix |
| --- | --- |
| `Could not generate an embedding via Ollama` | Ollama isn't running or model not pulled. `ollama serve`, then `ollama pull nomic-embed-text llama3.2`. |
| `Model returns N-dim vectors, but configured for 768` | Embedding model ≠ data model. Use `nomic-embed-text`, or set `KnowledgeChunk.EmbeddingDimensions = N` and `--reset`. |
| `SearchNotEnabled` / "requires additional configuration" | You're pointed at a MongoDB without search. Use the **Atlas CLI** deployment (above), and check the **port**. |
| Connection refused on the Mongo port | The local deployment stopped (e.g. Docker restarted). `atlas local list`; recreate with `atlas deployments setup ragdemo --type local --force` if needed. |
| Search returns 0 results right after `--reset` | Indexing lag — the app waits for it; if you bypassed that, just re-run without `--reset`. |
