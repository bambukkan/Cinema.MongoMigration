using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

public class MongoWriter(
    IMongoDatabase mongo,
    ILogger<MongoWriter> logger)
{
    public async Task WriteAsync(
        string collectionName,
        List<BsonDocument> documents)
    {
        if (documents.Count == 0)
            return;

        var collection = mongo.GetCollection<BsonDocument>(collectionName);

        var operations = documents.Select(document =>
            new ReplaceOneModel<BsonDocument>(
                Builders<BsonDocument>.Filter.Eq("_id", document["_id"]),
                document)
            {
                IsUpsert = true
            });

        var result = await collection.BulkWriteAsync(operations);

        logger.LogInformation(
            "{Collection}: inserted {Inserted}, matched {Matched}, modified {Modified}",
            collectionName,
            result.Upserts.Count,
            result.MatchedCount,
            result.ModifiedCount);
    }
}