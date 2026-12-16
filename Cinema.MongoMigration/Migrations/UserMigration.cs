using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using Npgsql;

public class UserMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer,
    IConfiguration config) : IMigration
{
    public async Task MigrateAsync()
    {
        var batchSize = config.GetValue<int>("Migration:BatchSize", 1000);

        const string sql = """
            SELECT user_id, source_id, external_user_id,
                   username, age_group, gender, occupation, zip_code
            FROM public.app_user
            ORDER BY user_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var documents = new List<BsonDocument>(batchSize);

        while (await reader.ReadAsync())
        {
            var document = new BsonDocument
            {
                { "_id", reader.GetInt64(0) },
                { "source_id", reader.GetInt32(1) },
                { "external_user_id", reader.GetString(2) }
            };

            if (!reader.IsDBNull(3))
                document.Add("username", reader.GetString(3));

            if (!reader.IsDBNull(4))
                document.Add("age_group", (int)reader.GetInt16(4));

            if (!reader.IsDBNull(5))
                document.Add("gender", reader.GetString(5));

            if (!reader.IsDBNull(6))
                document.Add("occupation", reader.GetString(6));

            if (!reader.IsDBNull(7))
                document.Add("zip_code", reader.GetString(7));

            documents.Add(document);

            if (documents.Count >= batchSize)
            {
                await writer.WriteAsync("users", documents);
                documents.Clear();
            }
        }

        if (documents.Count > 0)
            await writer.WriteAsync("users", documents);
    }
}