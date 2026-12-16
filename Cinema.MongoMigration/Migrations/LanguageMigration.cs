using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using Npgsql;

public class LanguageMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer) : IMigration
{
    public async Task MigrateAsync()
    {
        const string sql = 
            """
            SELECT language_code, name
            FROM public.language
            """;
        
        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var documents = new List<BsonDocument>();

        while (await reader.ReadAsync())
        {
            documents.Add(new BsonDocument
            {
                { "_id", reader.GetString(0) },
                { "name", reader.GetString(1) }
            });
        }

        await writer.WriteAsync("languages", documents);
    }
}