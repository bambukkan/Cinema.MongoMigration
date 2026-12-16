using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using Npgsql;

public class SeasonMigration(
    NpgsqlDataSource postgres,
    MongoWriter writer,
    IConfiguration config) : IMigration
{
    public async Task MigrateAsync()
    {
        var episodes = await GetEpisodesAsync();

        var batchSize = config.GetValue<int>("Migration:BatchSize", 1000);

        const string sql = """
            SELECT season_id, content_id, season_number, air_year
            FROM public.season
            ORDER BY season_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var documents = new List<BsonDocument>(batchSize);

        while (await reader.ReadAsync())
        {
            var seasonId = reader.GetInt64(0);

            var document = new BsonDocument
            {
                { "_id", seasonId },
                { "content_id", reader.GetInt64(1) },
                { "season_number", (int)reader.GetInt16(2) },
                { "episodes", episodes.GetValueOrDefault(seasonId) ?? new BsonArray() }
            };

            if (!reader.IsDBNull(3))
                document.Add("air_year", (int)reader.GetInt16(3));

            documents.Add(document);

            if (documents.Count >= batchSize)
            {
                await writer.WriteAsync("seasons", documents);
                documents.Clear();
            }
        }

        if (documents.Count > 0)
            await writer.WriteAsync("seasons", documents);
    }

    private async Task<Dictionary<long, BsonArray>> GetEpisodesAsync()
    {
        var ratings = await GetRatingsAsync();

        const string sql = """
            SELECT episode_id, season_id, episode_number,
                   title, air_year, air_date
            FROM public.episode
            ORDER BY season_id, episode_number, episode_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var episodes = new Dictionary<long, BsonArray>();

        while (await reader.ReadAsync())
        {
            var episodeId = reader.GetInt64(0);
            var seasonId = reader.GetInt64(1);

            var episode = new BsonDocument
            {
                { "episode_id", episodeId },
                { "episode_number", (int)reader.GetInt16(2) },
                { "ratings", ratings.GetValueOrDefault(episodeId) ?? new BsonArray() }
            };

            if (!reader.IsDBNull(3))
                episode.Add("title", reader.GetString(3));

            if (!reader.IsDBNull(4))
                episode.Add("air_year", (int)reader.GetInt16(4));

            if (!reader.IsDBNull(5))
            {
                var date = reader.GetFieldValue<DateOnly>(5);

                episode.Add("air_date",
                    date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
            }

            if (!episodes.TryGetValue(seasonId, out var array))
            {
                array = new BsonArray();
                episodes.Add(seasonId, array);
            }

            array.Add(episode);
        }

        return episodes;
    }

    private async Task<Dictionary<long, BsonArray>> GetRatingsAsync()
    {
        const string sql = """
            SELECT episode_id, source_id, rating_value, vote_count
            FROM public.episode_rating
            ORDER BY episode_id, source_id
            """;

        await using var command = postgres.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();

        var ratings = new Dictionary<long, BsonArray>();

        while (await reader.ReadAsync())
        {
            var episodeId = reader.GetInt64(0);

            var rating = new BsonDocument
            {
                { "source_id", reader.GetInt32(1) },
                { "rating_value", new BsonDecimal128(reader.GetDecimal(2)) },
                { "vote_count", reader.GetInt32(3) }
            };

            if (!ratings.TryGetValue(episodeId, out var array))
            {
                array = new BsonArray();
                ratings.Add(episodeId, array);
            }

            array.Add(rating);
        }

        return ratings;
    }
}