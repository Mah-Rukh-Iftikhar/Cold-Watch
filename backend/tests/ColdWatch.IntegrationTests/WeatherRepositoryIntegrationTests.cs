using ColdWatch.Application.Weather.Dtos;
using ColdWatch.Domain.Entities;
using ColdWatch.Infrastructure.Repositories.Alerts;
using ColdWatch.Infrastructure.Repositories.MasterData;
using ColdWatch.Infrastructure.Repositories.Weather;
using Dapper;
using FluentAssertions;

namespace ColdWatch.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class WeatherRepositoryIntegrationTests
{
    private readonly PostgresFixture _fixture;

    public WeatherRepositoryIntegrationTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task SaveSuccessAsync_PopulatesWeatherFetchId_SoRuleEngineCanReadReadings()
    {
        var locRepo = new LocationRepository(_fixture.ConnectionFactory);
        var weatherRepo = new WeatherRepository(_fixture.ConnectionFactory);
        var readingRepo = new WeatherReadingRepository(_fixture.ConnectionFactory);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var locId = await locRepo.InsertAsync(new Location
        {
            Name = $"WeatherIntLoc_{suffix}",
            Latitude = 31.52040m,
            Longitude = 74.35870m,
            ProviderKey = "31.5204,74.3587",
            IanaTimezone = "Asia/Karachi",
            Region = "Punjab",
            IsActive = true
        });

        try
        {
            var fetchedAt = DateTime.UtcNow;
            var current = new WeatherPoint(fetchedAt, 38.5m, 45.0m);
            var forecast = new[]
            {
                new WeatherPoint(fetchedAt.AddHours(1), 40.0m, 40.0m)
            };

            await weatherRepo.SaveSuccessAsync(locId, fetchedAt, new ProviderWeather(current, forecast));

            var lastSuccess = await weatherRepo.GetLastSuccessAsync(locId);
            lastSuccess.Should().NotBeNull();

            // Crucial regression guard: WeatherReadingRepository uses INNER JOIN weather_fetch
            // so this returns 0 rows if weather_fetch_id is ever left NULL.
            var readings = await readingRepo.GetByLocationSinceAsync(locId, new DateTimeOffset(fetchedAt.AddMinutes(-5), TimeSpan.Zero));
            readings.Should().HaveCount(2);
            readings.Should().Contain(r => r.TemperatureC == 38.5m && r.Humidity == 45.0m);
            readings.Should().Contain(r => r.TemperatureC == 40.0m && r.Humidity == 40.0m);
        }
        finally
        {
            using var conn = await _fixture.ConnectionFactory.CreateOpenConnectionAsync();
            await conn.ExecuteAsync("DELETE FROM weather_reading WHERE location_id = @locId", new { locId });
            await conn.ExecuteAsync("DELETE FROM weather_fetch WHERE location_id = @locId", new { locId });
            await conn.ExecuteAsync("DELETE FROM location WHERE id = @locId", new { locId });
        }
    }
}
