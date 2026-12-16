using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using Npgsql;

public class PersonMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer,
    IConfiguration config) : IMigration
{
    public async Task MigrateAsync()
    {
        var sources = await GetSourcesAsync();

        var batchSize = config.GetValue<int>("Migration:BatchSize", 1000);

        const string sql = """
            SELECT person_id, full_name, birth_year, death_year
            FROM public.person
            ORDER BY person_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var documents = new List<BsonDocument>(batchSize);

        while (await reader.ReadAsync())
        {
            var personId = reader.GetInt64(0);

            var document = new BsonDocument
            {
                { "_id", personId },
                { "full_name", reader.GetString(1) },
                { "sources", sources.GetValueOrDefault(personId) ?? new BsonArray() }
            };

            if (!reader.IsDBNull(2))
                document.Add("birth_year", (int)reader.GetInt16(2));

            if (!reader.IsDBNull(3))
                document.Add("death_year", (int)reader.GetInt16(3));

            documents.Add(document);

            if (documents.Count >= batchSize)
            {
                await writer.WriteAsync("persons", documents);
                documents.Clear();
            }
        }

        if (documents.Count > 0)
            await writer.WriteAsync("persons", documents);
    }

    private async Task<Dictionary<long, BsonArray>> GetSourcesAsync()
    {
        const string sql = """
            SELECT person_id, source_id, external_id, match_method
            FROM public.person_source
            ORDER BY person_id, source_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var sources = new Dictionary<long, BsonArray>();

        while (await reader.ReadAsync())
        {
            var personId = reader.GetInt64(0);

            var source = new BsonDocument
            {
                { "source_id", reader.GetInt32(1) },
                { "match_method", reader.GetString(3) }
            };

            if (!reader.IsDBNull(2))
                source.Add("external_id", reader.GetString(2));

            if (!sources.TryGetValue(personId, out var array))
            {
                array = new BsonArray();
                sources.Add(personId, array);
            }

            array.Add(source);
        }

        return sources;
    }
}