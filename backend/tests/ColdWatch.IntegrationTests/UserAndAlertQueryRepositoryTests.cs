using ColdWatch.Application.Alerts.Dtos;
using ColdWatch.Infrastructure.Persistence;
using ColdWatch.Infrastructure.Repositories.Alerts;
using ColdWatch.Infrastructure.Repositories.Auth;
using FluentAssertions;

namespace ColdWatch.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class UserAndAlertQueryRepositoryTests
{
    private readonly PostgresFixture _fixture;

    public UserAndAlertQueryRepositoryTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task UserRepository_List_And_GetByUsername_ExecuteCleanlyAgainstPostgres()
    {
        await using var uow = new DapperUnitOfWork(_fixture.ConnectionFactory);
        var repo = new UserRepository(_fixture.ConnectionFactory, uow);

        var users = await repo.ListAsync();
        users.Should().NotBeEmpty();

        var admin = await repo.GetByUsernameAsync("admin");
        admin.Should().NotBeNull();
        admin!.Username.Should().Be("admin");
    }

    [Fact]
    public async Task AlertQueryRepository_Query_And_GetDetail_ExecuteCleanlyAgainstPostgres()
    {
        var repo = new AlertQueryRepository(_fixture.ConnectionFactory);

        var page = await repo.QueryAsync(
            new AlertQuery { Page = 1, PageSize = 10 },
            new AlertAccessScope(IsAdmin: true, LocationIds: []),
            DateTimeOffset.UtcNow.AddMinutes(-15));

        page.Page.Should().Be(1);
        page.PageSize.Should().Be(10);

        var missing = await repo.GetDetailAsync(-1, DateTimeOffset.UtcNow.AddMinutes(-15));
        missing.Should().BeNull();
    }
}
