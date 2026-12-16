using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using Npgsql;

public class CountryMigration(
    NpgsqlDataSource postgres,
    IMongoDatabase mongo,
    ILogger<CountryMigration> logger)
{
    public async Task MigrateAsync()
    {
        const string sql = 
            """
            SELECT country_code, name
            FROM public.country
            """;
        
        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var documents = new List<BsonDocument>();

        while (await reader.ReadAsync())
        {
            var document = new BsonDocument
            {
                { "_id", reader.GetString(0) },
                { "name", reader.GetString(1) }
            };

            documents.Add(document);
        }
        var collection = mongo.GetCollection<BsonDocument>("countries");

        var operations = documents.Select(document =>
            new ReplaceOneModel<BsonDocument>(
                Builders<BsonDocument>.Filter.Eq("_id", document["_id"]),
                document)
            {
                IsUpsert = true
        });

        var result = await collection.BulkWriteAsync(operations);

        logger.LogInformation(
            "Countries: inserted {Inserted}, matched {Matched}, modified {Modified}",
            result.Upserts.Count,
            result.MatchedCount,
            result.ModifiedCount);
    }
}