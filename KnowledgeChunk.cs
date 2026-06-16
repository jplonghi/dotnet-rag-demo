using Microsoft.Extensions.VectorData;

namespace RagDemo;

/// <summary>
/// One retrievable unit of knowledge — a "chunk" of source text plus the embedding
/// (vector) that represents its meaning. This is the shape of a row in the vector store.
///
/// The <c>[VectorStore*]</c> attributes come from Microsoft.Extensions.VectorData and tell
/// any connector (MongoDB, in-memory, Azure AI Search, Qdrant, Postgres, …) how to map this
/// .NET type to its native storage + index. Define the model once, swap the database freely.
/// </summary>
public sealed class KnowledgeChunk
{
    /// <summary>
    /// Dimension count of the embedding vector. This MUST match the embedding model you use.
    ///   - nomic-embed-text  -> 768   (the default here)
    ///   - all-minilm        -> 384
    ///   - mxbai-embed-large -> 1024
    /// If you change the Ollama embedding model, change this number too (and re-ingest).
    /// </summary>
    public const int EmbeddingDimensions = 768;

    /// <summary>Primary key. The MongoDB connector requires the key to be a string.</summary>
    [VectorStoreKey]
    public string Id { get; set; } = default!;

    /// <summary>Where this chunk came from (file, URL, doc id…). Indexed so we could filter on it.</summary>
    [VectorStoreData(IsIndexed = true)]
    public string Source { get; set; } = default!;

    /// <summary>The original human-readable text. This is what we feed to the LLM as context.</summary>
    [VectorStoreData]
    public string Text { get; set; } = default!;

    /// <summary>
    /// The embedding: a list of floats that captures the meaning of <see cref="Text"/>.
    /// Cosine similarity between two such vectors ≈ how related two pieces of text are.
    /// We populate this manually (see Program.cs) by calling the Ollama embedding model.
    /// </summary>
    [VectorStoreVector(EmbeddingDimensions, DistanceFunction = DistanceFunction.CosineSimilarity)]
    public ReadOnlyMemory<float> Embedding { get; set; }
}
