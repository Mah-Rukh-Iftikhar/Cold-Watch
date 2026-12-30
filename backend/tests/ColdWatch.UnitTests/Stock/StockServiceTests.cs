using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.MasterData.Interfaces;
using ColdWatch.Application.Stock.Dtos;
using ColdWatch.Application.Stock.Interfaces;
using ColdWatch.Application.Stock.Services;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Exceptions;
using FluentAssertions;
using Moq;

namespace ColdWatch.UnitTests.Stock;

public class StockServiceTests
{
    private readonly Mock<IStockMovementRepository> _stock = new();
    private readonly Mock<IStorageRoomRepository> _rooms = new();
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<IRoomRequirementRepository> _requirements = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IClock> _clock = new();
    private readonly StockService _sut;
    private readonly DateTimeOffset _now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    public StockServiceTests()
    {
        _clock.SetupGet(c => c.UtcNow).Returns(_now);
        _sut = new StockService(
            _stock.Object,
            _rooms.Object,
            _products.Object,
            _requirements.Object,
            _uow.Object,
            _clock.Object);
    }

    [Fact]
    public async Task RecordAsync_ThrowsValidationException_WhenQuantityNotPositive()
    {
        var req = new MovementRequestDto(1, 2, 0m, "In", _now, null);

        Func<Task> act = () => _sut.RecordAsync(req, 7);

        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*greater than zero*");
    }

    [Fact]
    public async Task RecordAsync_ThrowsValidationException_WhenOccurredAtTooFarInFuture()
    {
        var req = new MovementRequestDto(1, 2, 10m, "In", _now.AddMinutes(6), null);

        Func<Task> act = () => _sut.RecordAsync(req, 7);

        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*future*");
    }

    [Fact]
    public async Task RecordAsync_ThrowsDomainRuleViolation_WhenProductInactive()
    {
        _rooms.Setup(r => r.GetAsync(1)).ReturnsAsync(OperationalRoom());
        _products.Setup(p => p.GetAsync(2)).ReturnsAsync(new Product { Id = 2, Name = "Milk", Unit = "kg", IsActive = false });

        Func<Task> act = () => _sut.RecordAsync(new MovementRequestDto(1, 2, 10m, "In", _now, null), 7);

        await act.Should().ThrowAsync<DomainRuleViolationException>()
            .WithMessage("*inactive*");
    }

    [Fact]
    public async Task RecordAsync_In_ThrowsDomainRuleViolation_WhenRoomNotOperational()
    {
        var room = OperationalRoom();
        room.Status = "Maintenance";
        _rooms.Setup(r => r.GetAsync(1)).ReturnsAsync(room);
        _products.Setup(p => p.GetAsync(2)).ReturnsAsync(CompatibleProduct());

        Func<Task> act = () => _sut.RecordAsync(new MovementRequestDto(1, 2, 10m, "In", _now, null), 7);

        await act.Should().ThrowAsync<DomainRuleViolationException>()
            .WithMessage("*Maintenance*");
        _uow.Verify(u => u.RollbackAsync(default), Times.Once);
    }

    [Fact]
    public async Task RecordAsync_In_ThrowsDomainRuleViolation_WhenProductUnitDiffersFromRoomCapacityUnit()
    {
        _rooms.Setup(r => r.GetAsync(1)).ReturnsAsync(OperationalRoom(capacityUnit: "kg"));
        _products.Setup(p => p.GetAsync(2)).ReturnsAsync(CompatibleProduct(unit: "boxes"));
        _requirements.Setup(r => r.GetEffectiveAsync(1, _now)).ReturnsAsync(MatchingRequirement());

        Func<Task> act = () => _sut.RecordAsync(new MovementRequestDto(1, 2, 10m, "In", _now, null), 7);

        await act.Should().ThrowAsync<DomainRuleViolationException>()
            .WithMessage("*Unit mismatch*");
        _uow.Verify(u => u.RollbackAsync(default), Times.Once);
    }

    [Fact]
    public async Task RecordAsync_In_ThrowsDomainRuleViolation_WhenCapacityExceeded()
    {
        _rooms.Setup(r => r.GetAsync(1)).ReturnsAsync(OperationalRoom(capacity: 100m));
        _products.Setup(p => p.GetAsync(2)).ReturnsAsync(CompatibleProduct());
        _requirements.Setup(r => r.GetEffectiveAsync(1, _now)).ReturnsAsync(MatchingRequirement());
        _stock.Setup(s => s.RoomTotalAsync(1, It.IsAny<DateTimeOffset>())).ReturnsAsync(95m);

        Func<Task> act = () => _sut.RecordAsync(new MovementRequestDto(1, 2, 10m, "In", _now, null), 7);

        await act.Should().ThrowAsync<DomainRuleViolationException>()
            .WithMessage("*Capacity exceeded*");
        _stock.Verify(s => s.LockRoomAsync(1), Times.Once);
        _uow.Verify(u => u.RollbackAsync(default), Times.Once);
    }

    [Fact]
    public async Task RecordAsync_In_AcquiresRoomAndProductLocksAndCommits()
    {
        _rooms.Setup(r => r.GetAsync(1)).ReturnsAsync(OperationalRoom(capacity: 100m));
        _products.Setup(p => p.GetAsync(2)).ReturnsAsync(CompatibleProduct());
        _requirements.Setup(r => r.GetEffectiveAsync(1, _now)).ReturnsAsync(MatchingRequirement());
        _stock.Setup(s => s.RoomTotalAsync(1, It.IsAny<DateTimeOffset>())).ReturnsAsync(40m);
        _stock.Setup(s => s.InsertAsync(It.IsAny<StockMovement>())).ReturnsAsync(99L);

        var result = await _sut.RecordAsync(new MovementRequestDto(1, 2, 25m, "In", _now, "delivery"), 7);

        result.Id.Should().Be(99L);
        result.Direction.Should().Be("In");
        result.Quantity.Should().Be(25m);
        _stock.Verify(s => s.LockRoomProductAsync(1, 2), Times.Once);
        _stock.Verify(s => s.LockRoomAsync(1), Times.Once);
        _uow.Verify(u => u.CommitAsync(default), Times.Once);
    }

    [Fact]
    public async Task RecordAsync_Out_RejectsWhenRunningBalanceWouldGoNegative()
    {
        _rooms.Setup(r => r.GetAsync(1)).ReturnsAsync(OperationalRoom());
        _products.Setup(p => p.GetAsync(2)).ReturnsAsync(CompatibleProduct());
        _stock.Setup(s => s.MinBalanceIfOutInsertedAsync(1, 2, _now, 50m)).ReturnsAsync(-10m);
        _stock.Setup(s => s.BalanceAsync(1, 2, It.IsAny<DateTimeOffset>())).ReturnsAsync(40m);

        Func<Task> act = () => _sut.RecordAsync(new MovementRequestDto(1, 2, 50m, "Out", _now, null), 7);

        await act.Should().ThrowAsync<DomainRuleViolationException>()
            .WithMessage("*Insufficient stock*");
        _uow.Verify(u => u.RollbackAsync(default), Times.Once);
    }

    [Fact]
    public async Task GetRoomStockAsync_ClampsPagingAndReturnsPagedResult()
    {
        _rooms.Setup(r => r.GetAsync(1)).ReturnsAsync(OperationalRoom());
        _stock.Setup(s => s.BalancesAsync(1, _now)).ReturnsAsync(Array.Empty<StockBalance>());
        _stock.Setup(s => s.CountMovementsAsync(1, _now)).ReturnsAsync(3);
        _stock.Setup(s => s.MovementsAsync(1, _now, 200, 0))
            .ReturnsAsync(new[] { new StockMovement { Id = 1, RoomId = 1, ProductId = 2, Quantity = 5m } });

        var result = await _sut.GetRoomStockAsync(1, _now, page: 0, pageSize: 500);

        result.Movements.Page.Should().Be(1);
        result.Movements.PageSize.Should().Be(200);
        result.Movements.TotalCount.Should().Be(3);
        result.Movements.Items.Should().ContainSingle();
    }

    private static StorageRoom OperationalRoom(decimal capacity = 1000m, string capacityUnit = "kg") => new()
    {
        Id = 1,
        Name = "Room A",
        LocationId = 10,
        Capacity = capacity,
        CapacityUnit = capacityUnit,
        Status = "Operational"
    };

    private static Product CompatibleProduct(string unit = "kg") => new()
    {
        Id = 2,
        Name = "Apples",
        Unit = unit,
        MinTempC = 0m,
        MaxTempC = 6m,
        MinHumidity = 70m,
        MaxHumidity = 95m,
        IsActive = true
    };

    private static RoomRequirement MatchingRequirement() => new()
    {
        Id = 5,
        RoomId = 1,
        MinTempC = 2m,
        MaxTempC = 4m,
        MinHumidity = 80m,
        MaxHumidity = 90m,
        AmbientMinC = 5m,
        AmbientMaxC = 35m
    };
}
