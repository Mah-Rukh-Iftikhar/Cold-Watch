using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Infrastructure.Persistence;

namespace ColdWatch.IntegrationTests;

public sealed class PostgresFixture
{
    public string ConnectionString { get; }
    public IDbConnectionFactory ConnectionFactory { get; }

    public PostgresFixture()
    {
        ConnectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=coldwatch_db;Username=coldwatch;Password=coldwatch_dev_pw";

        DapperConfiguration.Configure();
        DatabaseMigrator.Migrate(ConnectionString);
        ConnectionFactory = new NpgsqlConnectionFactory(ConnectionString);
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
