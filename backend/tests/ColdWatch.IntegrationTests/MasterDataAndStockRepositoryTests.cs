using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Exceptions;
using ColdWatch.Infrastructure.Persistence;
using ColdWatch.Infrastructure.Repositories.MasterData;
using ColdWatch.Infrastructure.Repositories.Stock;
using Dapper;
using FluentAssertions;

namespace ColdWatch.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class MasterDataAndStockRepositoryTests
{
    private readonly PostgresFixture _fixture;

    public MasterDataAndStockRepositoryTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Location_Insert_Get_Update_And_DuplicateConflict_WorkAgainstPostgres()
    {
        var repo = new LocationRepository(_fixture.ConnectionFactory);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var loc = new Location
        {
            Name = $"IntTestLoc_{suffix}",
            Latitude = 31.52040m,
            Longitude = 74.35870m,
            ProviderKey = "31.5204,74.3587",
            IanaTimezone = "Asia/Karachi",
            Region = "Punjab",
            IsActive = true
        };

        var id = await repo.InsertAsync(loc);
        try
        {
            var loaded = await repo.GetAsync(id);
            loaded.Should().NotBeNull();
            loaded!.Name.Should().Be(loc.Name);
            loaded.Region.Should().Be("Punjab");

            loaded.Region = "Sindh";
            (await repo.UpdateAsync(loaded)).Should().BeTrue();
            (await repo.GetAsync(id))!.Region.Should().Be("Sindh");

            // Duplicate insert must raise ConflictException (409)
            Func<Task> dupInsert = () => repo.InsertAsync(new Location
            {
                Name = loc.Name,
                Latitude = 31.5m,
                Longitude = 74.3m,
                ProviderKey = "31.5,74.3",
                IanaTimezone = "Asia/Karachi",
                Region = "Punjab"
            });
            await dupInsert.Should().ThrowAsync<ConflictException>();
        }
        finally
        {
            using var conn = await _fixture.ConnectionFactory.CreateOpenConnectionAsync();
            await conn.ExecuteAsync("DELETE FROM location WHERE id = @id", new { id });
        }
    }

    [Fact]
    public async Task Room_And_Product_Repositories_ExecuteCleanlyAgainstPostgres()
    {
        var locRepo = new LocationRepository(_fixture.ConnectionFactory);
        var roomRepo = new StorageRoomRepository(_fixture.ConnectionFactory);
        var reqRepo = new RoomRequirementRepository(_fixture.ConnectionFactory);
        var prodRepo = new ProductRepository(_fixture.ConnectionFactory);
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var locId = await locRepo.InsertAsync(new Location
        {
            Name = $"IntLoc2_{suffix}",
            Latitude = 24.86070m,
            Longitude = 67.00110m,
            ProviderKey = "24.8607,67.0011",
            IanaTimezone = "Asia/Karachi",
            Region = "Sindh",
            IsActive = true
        });
        int roomId = 0;
        int prodId = 0;

        try
        {
            roomId = await roomRepo.InsertAsync(new StorageRoom
            {
                Name = $"IntRoom_{suffix}",
                LocationId = locId,
                Capacity = 500m,
                CapacityUnit = "kg",
                Status = "Operational"
            });

            var reqId = await reqRepo.InsertAsync(new RoomRequirement
            {
                RoomId = roomId,
                MinTempC = 2m,
                MaxTempC = 6m,
                MinHumidity = 80m,
                MaxHumidity = 90m,
                AmbientMinC = 5m,
                AmbientMaxC = 40m,
                EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow)
            });
            reqId.Should().BeGreaterThan(0);

            var effective = await reqRepo.GetEffectiveAsync(roomId, DateTimeOffset.UtcNow);
            effective.Should().NotBeNull();
            effective!.Id.Should().Be(reqId);

            prodId = await prodRepo.InsertAsync(new Product
            {
                Name = $"IntProd_{suffix}",
                Unit = "kg",
                MinTempC = 0m,
                MaxTempC = 8m,
                MinHumidity = 75m,
                MaxHumidity = 95m,
                IsActive = true
            });
            (await prodRepo.GetAsync(prodId))!.Name.Should().Be($"IntProd_{suffix}");

            // Query read methods on StockMovementRepository to verify SQL column names
            await using var uow = new DapperUnitOfWork(_fixture.ConnectionFactory);
            var stockRepo = new StockMovementRepository(uow, _fixture.ConnectionFactory);
            (await stockRepo.BalancesAsync(roomId, DateTimeOffset.UtcNow)).Should().BeEmpty();
            (await stockRepo.CountMovementsAsync(roomId, DateTimeOffset.UtcNow)).Should().Be(0);
            (await stockRepo.MovementsAsync(roomId, DateTimeOffset.UtcNow, 10, 0)).Should().BeEmpty();

            await uow.BeginTransactionAsync();
            await stockRepo.LockRoomAsync(roomId);
            await stockRepo.LockRoomProductAsync(roomId, prodId);
            (await stockRepo.RoomTotalAsync(roomId, DateTimeOffset.UtcNow)).Should().Be(0m);
            await uow.RollbackAsync();
        }
        finally
        {
            using var conn = await _fixture.ConnectionFactory.CreateOpenConnectionAsync();
            if (roomId > 0)
            {
                await conn.ExecuteAsync("DELETE FROM room_requirement WHERE room_id = @roomId", new { roomId });
                await conn.ExecuteAsync("DELETE FROM storage_room WHERE id = @roomId", new { roomId });
            }
            if (prodId > 0)
                await conn.ExecuteAsync("DELETE FROM product WHERE id = @prodId", new { prodId });
            await conn.ExecuteAsync("DELETE FROM location WHERE id = @locId", new { locId });
        }
    }
}
