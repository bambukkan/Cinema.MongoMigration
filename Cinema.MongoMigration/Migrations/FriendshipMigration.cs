using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using Npgsql;

public class FriendshipMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer,
    IConfiguration config) : IMigration
{
    public async Task MigrateAsync()
    {
        var batchSize = config.GetValue<int>("Migration:BatchSize", 1000);

        const string sql = """
            SELECT user_id, friend_id, source_id, created_at
            FROM public.friendship
            ORDER BY user_id, friend_id, source_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var documents = new List<BsonDocument>(batchSize);

        while (await reader.ReadAsync())
        {
            var document = new BsonDocument
            {
                {
                    "_id", new BsonDocument
                    {
                        { "user_id", reader.GetInt64(0) },
                        { "friend_id", reader.GetInt64(1) },
                        { "source_id", reader.GetInt32(2) }
                    }
                }
            };

            if (!reader.IsDBNull(3)){
                document.Add("created_at", reader.GetDateTime(3));
            }

            documents.Add(document);

            if (documents.Count >= batchSize)
            {
                await writer.WriteAsync("friendships", documents);
                documents.Clear();
            }
        }

        if (documents.Count > 0)
            await writer.WriteAsync("friendships", documents);
    }
}