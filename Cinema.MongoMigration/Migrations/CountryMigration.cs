using MongoDB.Bson;
using Npgsql;

public class CountryMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer) : IMigration
{
    public async Task MigrateAsync()
    {
        const string sql = """
            SELECT country_code, name
            FROM public.country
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

        await writer.WriteAsync("countries", documents);
    }
}