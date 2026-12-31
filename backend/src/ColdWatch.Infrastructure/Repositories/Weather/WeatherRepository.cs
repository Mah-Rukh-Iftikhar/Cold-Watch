
using System.Data.Common;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Weather.Dtos;
using ColdWatch.Application.Weather.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using Dapper;

namespace ColdWatch.Infrastructure.Repositories.Weather;

public sealed class WeatherRepository : IWeatherRepository
{
    private readonly IDbConnectionFactory _factory;

    public WeatherRepository(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<CityToPoll>> GetCitiesWithRoomsAsync(
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT l.id, l.name, l.latitude, l.longitude
            FROM location l
            WHERE l.is_active = TRUE
              AND EXISTS (
                SELECT 1
                FROM storage_room r
                WHERE r.location_id = l.id
            )
            ORDER BY l.id;
            """;

        using var db = await _factory.CreateOpenConnectionAsync(ct);

        var rows = await db.QueryAsync<CityToPoll>(
            new CommandDefinition(sql, cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<bool> LocationExistsAsync(
        int locationId,
        CancellationToken ct = default)
    {
        using var db = await _factory.CreateOpenConnectionAsync(ct);

        return await db.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                "SELECT EXISTS (SELECT 1 FROM location WHERE id = @locationId);",
                new { locationId },
                cancellationToken: ct));
    }

    public async Task SaveSuccessAsync(
        int locationId,
        DateTime fetchedAt,
        ProviderWeather weather,
        CancellationToken ct = default)
    {
        const string fetchSql = """
            INSERT INTO weather_fetch
                (location_id, fetched_at, success)
            VALUES
                (@locationId, @fetchedAt, TRUE)
            RETURNING id;
            """;

        const string readingSql = """
            INSERT INTO weather_reading
                (location_id, weather_fetch_id, kind, applies_at, fetched_at,
                 temperature_c, humidity_pct)
            VALUES
                (@LocationId, @WeatherFetchId, @Kind, @AppliesAt, @FetchedAt,
                 @TemperatureC, @Humidity)
            ON CONFLICT (location_id, kind, applies_at, fetched_at)
            DO NOTHING;
            """;

        using var db = (DbConnection)
            await _factory.CreateOpenConnectionAsync(ct);

        await using var tx = await db.BeginTransactionAsync(ct);

        var weatherFetchId = await db.QuerySingleAsync<long>(
            new CommandDefinition(
                fetchSql,
                new { locationId, fetchedAt },
                tx,
                cancellationToken: ct));

        var rows = weather.Forecast
            .Select(p => ToRow(
                locationId,
                weatherFetchId,
                WeatherReadingKind.Forecast,
                p,
                fetchedAt))
            .Prepend(ToRow(
                locationId,
                weatherFetchId,
                WeatherReadingKind.Observation,
                weather.Current,
                fetchedAt))
            .ToList();

        await db.ExecuteAsync(
            new CommandDefinition(
                readingSql,
                rows,
                tx,
                cancellationToken: ct));

        await tx.CommitAsync(ct);
    }

    public async Task SaveFailureAsync(
        int locationId,
        DateTime fetchedAt,
        string error,
        CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO weather_fetch
                (location_id, fetched_at, success, error)
            VALUES
                (@locationId, @fetchedAt, FALSE, @error);
            """;

        using var db = await _factory.CreateOpenConnectionAsync(ct);

        await db.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { locationId, fetchedAt, error },
                cancellationToken: ct));
    }

    public async Task<DateTime?> GetLastSuccessAsync(
        int locationId,
        CancellationToken ct = default)
    {
        using var db = await _factory.CreateOpenConnectionAsync(ct);

        return await db.ExecuteScalarAsync<DateTime?>(
            new CommandDefinition(
                """
                SELECT MAX(fetched_at)
                FROM weather_fetch
                WHERE location_id = @locationId AND success;
                """,
                new { locationId },
                cancellationToken: ct));
    }

    public async Task<IReadOnlyList<WeatherReading>> GetLatestBatchAsync(
        int locationId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, location_id, kind, applies_at, fetched_at,
                   temperature_c, humidity_pct AS humidity
            FROM weather_reading
            WHERE location_id = @locationId
              AND fetched_at = (
                  SELECT MAX(fetched_at)
                  FROM weather_reading
                  WHERE location_id = @locationId
              )
            ORDER BY applies_at;
            """;

        using var db = await _factory.CreateOpenConnectionAsync(ct);

        var rows = await db.QueryAsync<WeatherReading>(
            new CommandDefinition(
                sql,
                new { locationId },
                cancellationToken: ct));

        return rows.ToList();
    }

    private static object ToRow(
        int locationId,
        long weatherFetchId,
        WeatherReadingKind kind,
        WeatherPoint point,
        DateTime fetchedAt)
    {
        return new
        {
            LocationId = locationId,
            WeatherFetchId = weatherFetchId,
            Kind = kind.ToString(),
            point.AppliesAt,
            FetchedAt = fetchedAt,
            point.TemperatureC,
            point.Humidity
        };
    }
}
