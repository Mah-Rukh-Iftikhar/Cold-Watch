using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using ColdWatch.Infrastructure.Persistence;
using ColdWatch.Infrastructure.Repositories.Alerts;
using FluentAssertions;

namespace ColdWatch.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class RuleEngineRepositoryTests
{
    private readonly PostgresFixture _fixture;

    public RuleEngineRepositoryTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task AlertRule_WeatherReading_And_RoomRequirement_Repositories_ExecuteCleanlyAgainstPostgres()
    {
        await using var uow = new DapperUnitOfWork(_fixture.ConnectionFactory);
        var ruleRepo = new AlertRuleRepository(_fixture.ConnectionFactory, uow);
        var rules = await ruleRepo.GetActiveRulesAsync();
        rules.Should().NotBeEmpty();

        var readingRepo = new WeatherReadingRepository(_fixture.ConnectionFactory);
        (await readingRepo.GetByLocationSinceAsync(-1, DateTimeOffset.UtcNow.AddDays(-1))).Should().BeEmpty();
        (await readingRepo.GetLatestSuccessfulForecastFetchAtAsync(-1, DateTimeOffset.UtcNow.AddDays(-1))).Should().BeNull();
        (await readingRepo.GetLatestSuccessfulObservationFetchAtAsync(-1)).Should().BeNull();
        (await readingRepo.GetLatestSuccessfulForecastReadingsAsync(-1, DateTimeOffset.UtcNow.AddDays(-1))).Should().BeEmpty();
        (await readingRepo.GetByIdAsync(-1)).Should().BeNull();

        var reqRepo = new RoomRequirementRepository(_fixture.ConnectionFactory);
        (await reqRepo.GetCurrentByLocationAsync(-1)).Should().BeEmpty();

        var alertRepo = new AlertRepository(_fixture.ConnectionFactory, uow);
        (await alertRepo.GetByIdAsync(-1)).Should().BeNull();
        (await alertRepo.GetActiveByIdentityAsync(-1, -1, WeatherReadingKind.Observation)).Should().BeNull();
    }
}
