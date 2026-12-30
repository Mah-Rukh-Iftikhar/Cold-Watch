using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.MasterData.Dtos;
using ColdWatch.Application.MasterData.Interfaces;
using ColdWatch.Application.MasterData.Services;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Exceptions;
using FluentAssertions;
using Moq;

namespace ColdWatch.UnitTests.MasterData;

public class MasterDataServiceTests
{
    private readonly Mock<ILocationRepository> _locations = new();
    private readonly Mock<IStorageRoomRepository> _rooms = new();
    private readonly Mock<IRoomRequirementRepository> _requirements = new();
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<IClock> _clock = new();
    private readonly MasterDataService _sut;

    public MasterDataServiceTests()
    {
        // 2026-06-15 20:00 UTC is 2026-06-16 01:00 in Asia/Karachi (+05:00).
        _clock.SetupGet(c => c.UtcNow).Returns(new DateTimeOffset(2026, 6, 15, 20, 0, 0, TimeSpan.Zero));
        _sut = new MasterDataService(_locations.Object, _rooms.Object, _requirements.Object, _products.Object, _clock.Object);
    }

    [Theory]
    [InlineData(2, 4, 80, 90, true)]
    [InlineData(0, 6, 70, 95, true)]
    [InlineData(-1, 4, 80, 90, false)]
    [InlineData(2, 7, 80, 90, false)]
    [InlineData(2, 4, 65, 90, false)]
    [InlineData(2, 4, 80, 98, false)]
    public void FitsInside_ChecksRoomBandContainmentInsideProductBand(
        decimal minTemp, decimal maxTemp, decimal minHum, decimal maxHum, bool expected)
    {
        var req = new RoomRequirement { MinTempC = minTemp, MaxTempC = maxTemp, MinHumidity = minHum, MaxHumidity = maxHum };
        var product = new Product { MinTempC = 0, MaxTempC = 6, MinHumidity = 70, MaxHumidity = 95 };

        req.FitsInside(product).Should().Be(expected);
    }

    [Fact]
    public async Task CreateLocation_ThrowsValidationException_WhenCoordinatesOutOfRange()
    {
        var dto = new LocationDto("Lahore", 95m, 74m, null, "Asia/Karachi", "Punjab");

        Func<Task> act = () => _sut.CreateLocation(dto);

        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*Coordinates*");
    }

    [Fact]
    public async Task CreateLocation_ThrowsValidationException_WhenTimezoneUnknown()
    {
        var dto = new LocationDto("Lahore", 31.5m, 74.3m, null, "Mars/Olympus_Mons", "Punjab");

        Func<Task> act = () => _sut.CreateLocation(dto);

        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*time zone*");
    }

    [Fact]
    public async Task CreateRoom_ThrowsValidationException_WhenCapacityNotPositive()
    {
        var dto = new RoomDto("Cold Room A", 1, 0m, "kg", "Operational");

        Func<Task> act = () => _sut.CreateRoom(dto);

        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*Capacity*");
    }

    [Fact]
    public async Task CreateRoom_ThrowsValidationException_WhenStatusInvalid()
    {
        var dto = new RoomDto("Cold Room A", 1, 500m, "kg", "Decommissioned");

        Func<Task> act = () => _sut.CreateRoom(dto);

        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*Status*");
    }

    [Fact]
    public async Task AddRequirement_RejectsDateBeforeTodayInRoomLocalTimezone()
    {
        _rooms.Setup(r => r.GetAsync(10)).ReturnsAsync(new StorageRoom { Id = 10, LocationId = 1, Name = "Room A" });
        _locations.Setup(l => l.GetAsync(1)).ReturnsAsync(new Location { Id = 1, Name = "Lahore", IanaTimezone = "Asia/Karachi" });

        // UTC date is 2026-06-15, but local date in Asia/Karachi is already 2026-06-16.
        var dto = new RequirementDto(2m, 4m, 80m, 90m, 10m, 35m, new DateOnly(2026, 6, 15));

        Func<Task> act = () => _sut.AddRequirement(10, dto, 7);

        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*past*");
    }

    [Fact]
    public async Task AddRequirement_SkipsOutOfBandWarningQuery_WhenInsertThrowsConflict()
    {
        _rooms.Setup(r => r.GetAsync(10)).ReturnsAsync(new StorageRoom { Id = 10, LocationId = 1, Name = "Room A" });
        _locations.Setup(l => l.GetAsync(1)).ReturnsAsync(new Location { Id = 1, Name = "Lahore", IanaTimezone = "Asia/Karachi" });
        _requirements.Setup(r => r.InsertAsync(It.IsAny<RoomRequirement>()))
            .ThrowsAsync(new ConflictException("Duplicate effective_from"));

        var dto = new RequirementDto(2m, 4m, 80m, 90m, 10m, 35m, new DateOnly(2026, 6, 16));

        Func<Task> act = () => _sut.AddRequirement(10, dto, 7);

        await act.Should().ThrowAsync<ConflictException>();
        _requirements.Verify(r => r.ProductsOutOfBandAsync(It.IsAny<int>(), It.IsAny<RoomRequirement>()), Times.Never);
    }

    [Fact]
    public async Task AddRequirement_InsertsVersionAndReturnsOutOfBandWarnings()
    {
        var warning = new OutOfBandProductDto(3, "Berries", 120m);
        _rooms.Setup(r => r.GetAsync(10)).ReturnsAsync(new StorageRoom { Id = 10, LocationId = 1, Name = "Room A" });
        _locations.Setup(l => l.GetAsync(1)).ReturnsAsync(new Location { Id = 1, Name = "Lahore", IanaTimezone = "Asia/Karachi" });
        _requirements.Setup(r => r.InsertAsync(It.IsAny<RoomRequirement>())).ReturnsAsync(42);
        _requirements.Setup(r => r.ProductsOutOfBandAsync(10, It.IsAny<RoomRequirement>()))
            .ReturnsAsync(new[] { warning });

        var dto = new RequirementDto(2m, 4m, 80m, 90m, 10m, 35m, new DateOnly(2026, 6, 16));

        var result = await _sut.AddRequirement(10, dto, 7);

        result.Requirement.Id.Should().Be(42);
        result.Requirement.EffectiveFrom.Should().Be(new DateOnly(2026, 6, 16));
        result.Warnings.Should().ContainSingle().Which.Should().BeEquivalentTo(warning);
    }
}
