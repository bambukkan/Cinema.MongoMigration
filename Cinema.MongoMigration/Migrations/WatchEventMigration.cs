using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using Npgsql;

public class WatchEventMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer,
    IConfiguration config) : IMigration
{
    public async Task MigrateAsync()
    {
        var batchSize = config.GetValue<int>("Migration:BatchSize", 1000);

        const string sql = """
            SELECT event_id, user_id, content_id,
                   source_id, started_at, watch_duration_seconds
            FROM public.watch_event
            ORDER BY event_id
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
                { "started_at", reader.GetDateTime(4) },
                { "watch_duration_seconds", reader.GetInt32(5) }
            });

            if (documents.Count >= batchSize)
            {
                await writer.WriteAsync("watch_events", documents);
                documents.Clear();
            }
        }

        if (documents.Count > 0)
            await writer.WriteAsync("watch_events", documents);
    }
}