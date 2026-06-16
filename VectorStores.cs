using Microsoft.Extensions.VectorData;
using Microsoft.SemanticKernel.Connectors.InMemory;
using Microsoft.SemanticKernel.Connectors.MongoDB;
using MongoDB.Driver;

namespace RagDemo;

/// <summary>What <see cref="VectorStores.Create"/> hands back to the program.</summary>
/// <param name="Store">The provider-agnostic vector store the rest of the app talks to.</param>
/// <param name="MongoDatabase">Raw Mongo handle (only set for the mongodb provider) — used to wait for the search index.</param>
/// <param name="RequiresAtlasSearch">True if this provider builds an Atlas-style vector search index we must wait on.</param>
public sealed record StoreBundle(VectorStore Store, IMongoDatabase? MongoDatabase, bool RequiresAtlasSearch);

/// <summary>
/// The whole point of Microsoft.Extensions.VectorData: the application code (ingest + search)
/// is written against the abstract <see cref="VectorStore"/> / <see cref="VectorStoreCollection{TKey,TRecord}"/>.
/// Choosing a backend is a ONE-LINE change, isolated here.
/// </summary>
public static class VectorStores
{
    public static StoreBundle Create(AppConfig cfg)
    {
        switch (cfg.Provider)
        {
            case "inmemory":
                // In-process store. No external service, instant startup, perfect for learning the
                // API and for unit tests — but everything is lost when the process exits.
                return new StoreBundle(new InMemoryVectorStore(), MongoDatabase: null, RequiresAtlasSearch: false);

            case "mongodb":
                // Real persistence + a real vector index. Requires a MongoDB deployment that supports
                // Atlas Search / Vector Search (run a local one with the Atlas CLI, see README.md).
                var client = new MongoClient(cfg.MongoConnectionString);
                var database = client.GetDatabase(cfg.MongoDatabase);
                return new StoreBundle(new MongoVectorStore(database), database, RequiresAtlasSearch: true);

            default:
                throw new InvalidOperationException(
                    $"Unknown VectorStore provider '{cfg.Provider}'. Use 'mongodb' or 'inmemory'.");
        }
    }
}
