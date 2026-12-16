using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using Npgsql;

public class RatingMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer,
    IConfiguration config) : IMigration
{
    public async Task MigrateAsync()
    {
        var batchSize = config.GetValue<int>("Migration:BatchSize", 1000);

        const string sql = """
            SELECT rating_id, user_id, content_id,
                   source_id, rating_value, rated_at
            FROM public.rating_event
            ORDER BY rating_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var documents = new List<BsonDocument>(batchSize);

        while (await reader.ReadAsync())
        {
            documents.Add(new BsonDocument
            {
                { "_id", reader.GetInt64(0) },
                { "user_id", reader.GetInt64(1) },
                { "content_id", reader.GetInt64(2) },
                { "source_id", reader.GetInt32(3) },
                { "rating_value", new BsonDecimal128(reader.GetDecimal(4)) },
                { "rated_at", reader.GetDateTime(5) }
            });

            if (documents.Count >= batchSize)
            {
                await writer.WriteAsync("ratings", documents);
                documents.Clear();
            }
        }

        if (documents.Count > 0)
            await writer.WriteAsync("ratings", documents);
    }
}