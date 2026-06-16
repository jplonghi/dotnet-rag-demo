using MongoDB.Bson;
using MongoDB.Driver;

namespace RagDemo;

/// <summary>
/// MongoDB-specific helper. When the connector creates the vector search index, the index is
/// built ASYNCHRONOUSLY by Atlas Search — for a few seconds after creation a $vectorSearch query
/// returns nothing (or errors). This polls until the index is actually queryable.
///
/// This is also where we surface the most common setup mistake clearly: pointing the demo at a
/// plain `mongo` image, which does not support search indexes at all.
/// </summary>
public static class MongoSearchIndex
{
    public static async Task WaitUntilQueryableAsync(
        IMongoDatabase database,
        string collectionName,
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        var collection = database.GetCollection<BsonDocument>(collectionName);
        var deadline = DateTime.UtcNow + timeout;

        while (true)
        {
            List<BsonDocument> indexes;
            try
            {
                // $listSearchIndexes only exists on deployments with Atlas Search (e.g. atlas-local).
                var pipeline = new[] { new BsonDocument("$listSearchIndexes", new BsonDocument()) };
                using var cursor = await collection.AggregateAsync<BsonDocument>(pipeline, cancellationToken: ct);
                indexes = await cursor.ToListAsync(ct);
            }
            catch (MongoCommandException ex)
            {
                throw new InvalidOperationException(
                    "This MongoDB deployment does not support Atlas Search / Vector Search ($listSearchIndexes failed). " +
                    "Use a local Atlas deployment (see README.md, 'atlas deployments setup'), or run with '--provider inmemory'.",
                    ex);
            }

            if (indexes.Any(i => i.GetValue("queryable", false).ToBoolean()))
                return;

            if (DateTime.UtcNow > deadline)
                throw new TimeoutException(
                    $"Vector search index on '{collectionName}' was not queryable within {timeout.TotalSeconds:N0}s.");

            await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }
    }
}
