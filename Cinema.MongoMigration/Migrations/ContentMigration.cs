using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using Npgsql;

public class ContentMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer,
    IConfiguration config) : IMigration
{
    public async Task MigrateAsync()
    {
        var content = await GetContentAsync();

        await AddGenresAsync(content);
        await AddCountriesAsync(content);
        await AddLanguagesAsync(content);
        await AddAgeRatingsAsync(content);
        await AddExternalRatingsAsync(content);
        await AddSourcesAsync(content);
        await AddCreditsAsync(content);
        await AddSeasonsCountAsync(content);
        await AddUserRatingsAsync(content);

        var batchSize = config.GetValue<int>("Migration:BatchSize", 1000);

        foreach (var batch in content.Values.Chunk(batchSize))
        {
            await writer.WriteAsync("content", batch.ToList());
        }
    }

    private async Task<Dictionary<long, BsonDocument>> GetContentAsync()
    {
        const string sql = """
            SELECT content_id, content_type_code, is_animated,
                primary_title, original_title, release_year,
                end_year, runtime_minutes, overview
            FROM public.content
            ORDER BY content_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var content = new Dictionary<long, BsonDocument>();

        while (await reader.ReadAsync())
        {
            var contentId = reader.GetInt64(0);

            var document = new BsonDocument
            {
                { "_id", contentId },
                { "content_type_code", reader.GetString(1) },
                { "is_animated", reader.GetBoolean(2) },
                { "primary_title", reader.GetString(3) },
                { "genres", new BsonArray() },
                { "countries", new BsonArray() },
                { "languages", new BsonArray() },
                { "age_ratings", new BsonArray() },
                { "external_ratings", new BsonArray() },
                { "sources", new BsonArray() },
                { "user_rating_count", 0L }
            };

            if (document["is_animated"].AsBoolean)
                document.Add("voice_actors", new BsonArray());
            else
                document.Add("actors", new BsonArray());

            document.Add("directors", new BsonArray());
            if (document["content_type_code"].AsString == "series")
                document.Add("seasons_count", 0L);

            if (!reader.IsDBNull(4))
                document.Add("original_title", reader.GetString(4));

            if (!reader.IsDBNull(5))
                document.Add("release_year", (int)reader.GetInt16(5));

            if (!reader.IsDBNull(6))
                document.Add("end_year", (int)reader.GetInt16(6));

            if (!reader.IsDBNull(7))
                document.Add("runtime_minutes", (int)reader.GetInt16(7));

            if (!reader.IsDBNull(8))
                document.Add("overview", reader.GetString(8));

            content.Add(contentId, document);
        }

        return content;
    }

    private async Task AddGenresAsync(Dictionary<long, BsonDocument> content)
    {
        const string sql = """
            SELECT cg.content_id, g.name
            FROM public.content_genre cg
            JOIN public.genre g ON cg.genre_id = g.genre_id
            ORDER BY cg.content_id, g.name
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var contentId = reader.GetInt64(0);

            content[contentId]["genres"]
                .AsBsonArray.Add(reader.GetString(1));
        }
    }

    private async Task AddCountriesAsync(
        Dictionary<long, BsonDocument> content)
    {
        const string sql = """
            SELECT content_id, country_code
            FROM public.content_country
            ORDER BY content_id, country_code
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var contentId = reader.GetInt64(0);

            content[contentId]["countries"]
                .AsBsonArray.Add(reader.GetString(1));
        }
    }

    private async Task AddLanguagesAsync(
        Dictionary<long, BsonDocument> content)
    {
        const string sql = """
            SELECT content_id, language_code
            FROM public.content_language
            ORDER BY content_id, language_code
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var contentId = reader.GetInt64(0);

            content[contentId]["languages"]
                .AsBsonArray.Add(reader.GetString(1));
        }
    }

    private async Task AddAgeRatingsAsync(
        Dictionary<long, BsonDocument> content)
    {
        const string sql = """
            SELECT car.content_id,
                car.country_code,
                car.scheme,
                car.rating,
                car.source_id,
                ar.min_age
            FROM public.content_age_rating car
            JOIN public.age_rating ar
                ON car.scheme = ar.scheme
                AND car.rating = ar.rating
            ORDER BY car.content_id, car.country_code
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var document = content[reader.GetInt64(0)];

            var ageRating = new BsonDocument
            {
                { "country_code", reader.GetString(1) },
                { "scheme", reader.GetString(2) },
                { "rating", reader.GetString(3) },
                { "source_id", reader.GetInt32(4) }
            };

            document["age_ratings"].AsBsonArray.Add(ageRating);

            if (!reader.IsDBNull(5))
            {
                var age = (int)reader.GetInt16(5);

                if (!document.Contains("min_age") || age > document["min_age"].AsInt32)
                    document["min_age"] = age;
            }
        }
    }

    private async Task AddExternalRatingsAsync(
        Dictionary<long, BsonDocument> content)
    {
        const string sql = """
            SELECT content_id, source_id, rating_value, vote_count
            FROM public.content_rating
            ORDER BY content_id, source_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var document = content[reader.GetInt64(0)];

            var rating = new BsonDocument
            {
                { "source_id", reader.GetInt32(1) },
                { "rating_value", new BsonDecimal128(reader.GetDecimal(2)) },
                { "vote_count", reader.GetInt32(3) }
            };

            document["external_ratings"].AsBsonArray.Add(rating);
        }
    }

    private async Task AddSourcesAsync(
        Dictionary<long, BsonDocument> content)
    {
        const string sql = """
            SELECT content_id, source_id, external_id,
                match_method, is_primary
            FROM public.content_source
            ORDER BY content_id, source_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var document = content[reader.GetInt64(0)];

            var source = new BsonDocument
            {
                { "source_id", reader.GetInt32(1) },
                { "external_id", reader.GetString(2) },
                { "match_method", reader.GetString(3) },
                { "is_primary", reader.GetBoolean(4) }
            };

            document["sources"].AsBsonArray.Add(source);
        }
    }

    private async Task<Dictionary<long, BsonArray>> GetCreditSourcesAsync()
    {
        const string sql = """
            SELECT credit_id, source_id
            FROM public.credit_source
            ORDER BY credit_id, source_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var sources = new Dictionary<long, BsonArray>();

        while (await reader.ReadAsync())
        {
            var creditId = reader.GetInt64(0);

            if (!sources.TryGetValue(creditId, out var array))
            {
                array = new BsonArray();
                sources.Add(creditId, array);
            }

            array.Add(reader.GetInt32(1));
        }

        return sources;
    }

    private async Task AddCreditsAsync(Dictionary<long, BsonDocument> content)
    {
        var sources = await GetCreditSourcesAsync();

        const string sql = """
            SELECT cc.credit_id,
                cc.content_id,
                cc.person_id,
                p.full_name,
                rt.code,
                cc.language_code,
                cc.character_name,
                cc.billing_order
            FROM public.content_credit cc
            JOIN public.person p
                ON cc.person_id = p.person_id
            JOIN public.role_type rt
                ON cc.role_type_id = rt.role_type_id
            ORDER BY cc.billing_order, cc.credit_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var creditId = reader.GetInt64(0);
            var contentId = reader.GetInt64(1);
            var role = reader.GetString(4);

            var credit = new BsonDocument
            {
                { "credit_id", creditId },
                { "person_id", reader.GetInt64(2) },
                { "full_name", reader.GetString(3) },
                { "source_ids", sources.GetValueOrDefault(creditId) ?? new BsonArray() }
            };

            if (!reader.IsDBNull(5))
                credit.Add("language_code", reader.GetString(5));

            if (!reader.IsDBNull(6))
                credit.Add("character_name", reader.GetString(6));

            if (!reader.IsDBNull(7))
                credit.Add("billing_order", (int)reader.GetInt16(7));

            var arrayName = role switch
            {
                "actor" => "actors",
                "voice_actor" => "voice_actors",
                "director" => "directors",
                _ => throw new InvalidOperationException(
                    $"Unknown role: {role}")
            };

            content[contentId][arrayName].AsBsonArray.Add(credit);
        }
    }

    private async Task AddSeasonsCountAsync(Dictionary<long, BsonDocument> content)
    {
        const string sql = """
            SELECT content_id, COUNT(*)
            FROM public.season
            GROUP BY content_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var contentId = reader.GetInt64(0);

            content[contentId]["seasons_count"] = reader.GetInt64(1);
        }
    }

    private async Task AddUserRatingsAsync(
        Dictionary<long, BsonDocument> content)
    {
        const string sql = """
            SELECT content_id,
                ROUND(AVG(rating_value), 2),
                COUNT(*)
            FROM (
                SELECT DISTINCT ON (user_id, content_id)
                    user_id, content_id, rating_value
                FROM public.rating_event
                ORDER BY user_id, content_id,
                        rated_at DESC, rating_id DESC
            ) AS latest_ratings
            GROUP BY content_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var document = content[reader.GetInt64(0)];

            document["user_rating"] =
                new BsonDecimal128(reader.GetDecimal(1));

            document["user_rating_count"] = reader.GetInt64(2);
        }
    }

    
}

