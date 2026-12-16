using MongoDB.Bson;
using Npgsql;

public class DataSourceMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer) : IMigration
{
    public async Task MigrateAsync()
    {
        const string sql = """
            SELECT source_id, code, name, homepage_url,
                   data_url, commit_sha, retrieved_at,
                   rating_scale, is_synthetic
            FROM public.data_source
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var documents = new List<BsonDocument>();

        while (await reader.ReadAsync())
        {
            var document = new BsonDocument
            {
                { "_id", reader.GetInt32(0) },
                { "code", reader.GetString(1) },
                { "name", reader.GetString(2) },
                { "is_synthetic", reader.GetBoolean(8) }
            };

            if (!reader.IsDBNull(3))
                document.Add("homepage_url", reader.GetString(3));

            if (!reader.IsDBNull(4))
                document.Add("data_url", reader.GetString(4));

            if (!reader.IsDBNull(5))
                document.Add("commit_sha", reader.GetString(5));

            if (!reader.IsDBNull(6))
            {
                var date = reader.GetFieldValue<DateOnly>(6);

                document.Add("retrieved_at",
                    date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
            }

            if (!reader.IsDBNull(7))
                document.Add("rating_scale",
                    new BsonDecimal128(reader.GetDecimal(7)));

            documents.Add(document);
        }

        await writer.WriteAsync("data_sources", documents);
    }
}