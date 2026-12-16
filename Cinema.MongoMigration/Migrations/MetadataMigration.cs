using MongoDB.Bson;
using Npgsql;

public class MetadataMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer) : IMigration
{
    public async Task MigrateAsync()
    {
        var document = new BsonDocument
        {
            { "_id", "cinema_lab4" },
            { "genres", await GetGenresAsync() },
            { "content_types", await GetContentTypesAsync() },
            { "role_types", await GetRoleTypesAsync() }
        };

        await writer.WriteAsync("migration_metadata", [document]);
    }

    private async Task<BsonArray> GetGenresAsync()
    {
        const string sql = """
            SELECT genre_id, name
            FROM public.genre
            ORDER BY genre_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var genres = new BsonArray();

        while (await reader.ReadAsync())
        {
            genres.Add(new BsonDocument
            {
                { "genre_id", Convert.ToInt32(reader.GetValue(0)) },
                { "name", reader.GetString(1) }
            });
        }

        return genres;
    }

    private async Task<BsonArray> GetContentTypesAsync()
    {
        const string sql = """
            SELECT content_type_code, name
            FROM public.content_type
            ORDER BY content_type_code
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var contentTypes = new BsonArray();

        while (await reader.ReadAsync())
        {
            contentTypes.Add(new BsonDocument
            {
                { "content_type_code", reader.GetString(0) },
                { "name", reader.GetString(1) }
            });
        }

        return contentTypes;
    }

    private async Task<BsonArray> GetRoleTypesAsync()
    {
        const string sql = """
            SELECT role_type_id, code, name
            FROM public.role_type
            ORDER BY role_type_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var roleTypes = new BsonArray();

        while (await reader.ReadAsync())
        {
            roleTypes.Add(new BsonDocument
            {
                { "role_type_id", Convert.ToInt32(reader.GetValue(0)) },
                { "code", reader.GetString(1) },
                { "name", reader.GetString(2) }
            });
        }

        return roleTypes;
    }
}