using Microsoft.Extensions.Configuration;

namespace RagDemo;

/// <summary>
/// Strongly-typed settings. Resolution order (last wins):
///   1. appsettings.json
///   2. environment variables prefixed RAG_  (e.g. RAG_VectorStore__Provider=inmemory)
///   3. CLI flags: --provider inmemory|mongodb , --reset
/// </summary>
public sealed class AppConfig
{
    public required string OllamaEndpoint { get; init; }
    public required string EmbeddingModel { get; init; }
    public required string ChatModel { get; init; }

    /// <summary>"mongodb" or "inmemory".</summary>
    public required string Provider { get; init; }

    public required string MongoConnectionString { get; init; }
    public required string MongoDatabase { get; init; }
    public required string CollectionName { get; init; }

    /// <summary>How many chunks to retrieve and feed to the model per question.</summary>
    public required int TopK { get; init; }

    /// <summary>--reset : drop the collection and re-ingest from scratch.</summary>
    public bool Reset { get; init; }

    public static AppConfig Load(string[] args)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables(prefix: "RAG_")
            .Build();

        string? providerOverride = null;
        bool reset = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is "--provider" or "-p" && i + 1 < args.Length) providerOverride = args[++i];
            else if (args[i] is "--reset") reset = true;
        }

        return new AppConfig
        {
            OllamaEndpoint = config["Ollama:Endpoint"] ?? "http://localhost:11434/",
            EmbeddingModel = config["Ollama:EmbeddingModel"] ?? "nomic-embed-text",
            ChatModel = config["Ollama:ChatModel"] ?? "llama3.2",
            Provider = (providerOverride ?? config["VectorStore:Provider"] ?? "mongodb").ToLowerInvariant(),
            MongoConnectionString = config["Mongo:ConnectionString"] ?? "mongodb://localhost:27017/?directConnection=true",
            MongoDatabase = config["Mongo:Database"] ?? "ragdemo",
            CollectionName = config["Mongo:Collection"] ?? "knowledge",
            TopK = int.TryParse(config["Rag:TopK"], out var k) ? k : 3,
            Reset = reset,
        };
    }
}
