using MongoDB.Bson;
using Npgsql;

public class AgeRatingMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer) : IMigration
{
    public async Task MigrateAsync()
    {
        const string sql = """
            SELECT scheme, rating, min_age, description
            FROM public.age_rating
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var documents = new List<BsonDocument>();

        while (await reader.ReadAsync())
        {
            var document = new BsonDocument
            {
                {
                    "_id", new BsonDocument
                    {
                        { "scheme", reader.GetString(0) },
                        { "rating", reader.GetString(1) }
                    }
                }
            };

            if (!reader.IsDBNull(2))
                document.Add("min_age", Convert.ToInt32(reader.GetValue(2)));

            if (!reader.IsDBNull(3))
                document.Add("description", reader.GetString(3));

            documents.Add(document);
        }

        await writer.WriteAsync("age_ratings", documents);
    }
}