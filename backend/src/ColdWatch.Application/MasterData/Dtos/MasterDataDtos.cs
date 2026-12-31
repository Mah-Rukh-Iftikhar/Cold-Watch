using System.ComponentModel.DataAnnotations;
using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.MasterData.Dtos;

public record LocationDto([Required] string Name, decimal Latitude, decimal Longitude,
    string? ProviderKey, string IanaTimezone, [Required] string Region, bool IsActive = true);

public record RoomDto([Required] string Name, int LocationId, decimal Capacity, string CapacityUnit, string Status);

public record RequirementDto(decimal MinTempC, decimal MaxTempC, decimal MinHumidity, decimal MaxHumidity,
    decimal AmbientMinC, decimal AmbientMaxC, DateOnly? EffectiveFrom);

/// <summary>Returned when a new requirement version is created. Warnings list stored products that no longer fit.</summary>
public record RequirementCreatedDto(RoomRequirement Requirement, IReadOnlyList<OutOfBandProductDto> Warnings);
public record OutOfBandProductDto(int ProductId, string ProductName, decimal OnHand);

public record ProductDto([Required] string Name, [Required] string Unit, decimal MinTempC, decimal MaxTempC,
    decimal MinHumidity, decimal MaxHumidity, bool IsActive = true);
