using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.MasterData.Dtos;
using ColdWatch.Application.MasterData.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;

namespace ColdWatch.Application.MasterData.Services;

public class MasterDataService(ILocationRepository locations, IStorageRoomRepository rooms,
    IRoomRequirementRepository requirements, IProductRepository products, IClock clock)
{
    // ---------- locations ----------
    public Task<IReadOnlyList<Location>> ListLocations() => locations.ListAsync();
    public async Task<Location> GetLocation(int id) => await locations.GetAsync(id) ?? throw new NotFoundException($"Location {id} not found");

    public async Task<Location> CreateLocation(LocationDto d)
    {
        var l = MapLocation(new Location(), d);
        l.Id = await locations.InsertAsync(l);
        return l;
    }
    public async Task<Location> UpdateLocation(int id, LocationDto d)
    {
        var l = MapLocation(await GetLocation(id), d);
        await locations.UpdateAsync(l);
        return l;
    }
    static Location MapLocation(Location l, LocationDto d)
    {
        if (d.Latitude is < -90 or > 90 || d.Longitude is < -180 or > 180) throw new ValidationException("Coordinates out of range");
        try { TimeZoneInfo.FindSystemTimeZoneById(d.IanaTimezone); }
        catch (Exception) { throw new ValidationException($"Unknown IANA time zone '{d.IanaTimezone}'"); }
        l.Name = d.Name.Trim(); l.Latitude = d.Latitude; l.Longitude = d.Longitude;
        l.ProviderKey = string.IsNullOrWhiteSpace(d.ProviderKey) ? $"{d.Latitude},{d.Longitude}" : d.ProviderKey;
        l.IanaTimezone = d.IanaTimezone; l.Region = d.Region.Trim(); l.IsActive = d.IsActive;
        return l;
    }

    // ---------- rooms ----------
    public Task<IReadOnlyList<StorageRoom>> ListRooms(int? locationId) => rooms.ListAsync(locationId);
    public async Task<StorageRoom> GetRoom(int id) => await rooms.GetAsync(id) ?? throw new NotFoundException($"Room {id} not found");

    public async Task<StorageRoom> CreateRoom(RoomDto d)
    {
        var r = await MapRoom(new StorageRoom(), d);
        r.Id = await rooms.InsertAsync(r);
        return r;
    }
    public async Task<StorageRoom> UpdateRoom(int id, RoomDto d)
    {
        var r = await MapRoom(await GetRoom(id), d);
        await rooms.UpdateAsync(r);
        return r;
    }
    async Task<StorageRoom> MapRoom(StorageRoom r, RoomDto d)
    {
        if (d.Capacity <= 0) throw new ValidationException("Capacity must be positive");
        if (!Enum.TryParse<RoomStatus>(d.Status, ignoreCase: false, out _)) throw new ValidationException("Status must be Operational, Maintenance or Offline");
        if (await locations.GetAsync(d.LocationId) is null) throw new ValidationException($"Location {d.LocationId} does not exist");
        r.Name = d.Name.Trim(); r.LocationId = d.LocationId; r.Capacity = d.Capacity;
        r.CapacityUnit = string.IsNullOrWhiteSpace(d.CapacityUnit) ? "kg" : d.CapacityUnit; r.Status = d.Status;
        return r;
    }

    // ---------- requirements (append-only versions) ----------
    public async Task<IReadOnlyList<RoomRequirement>> RequirementHistory(int roomId)
    { await GetRoom(roomId); return await requirements.HistoryAsync(roomId); }

    public async Task<RequirementCreatedDto> AddRequirement(int roomId, RequirementDto d, int userId)
    {
        var room = await GetRoom(roomId);
        var loc = await GetLocation(room.LocationId);
        if (d.MinTempC >= d.MaxTempC) throw new ValidationException("MinTempC must be below MaxTempC");
        if (d.MinHumidity > d.MaxHumidity || d.MinHumidity < 0 || d.MaxHumidity > 100) throw new ValidationException("Humidity band must be within 0..100 and min <= max");
        if (d.AmbientMinC >= d.AmbientMaxC) throw new ValidationException("AmbientMinC must be below AmbientMaxC");

        // effective_from is a LOCAL date at the room's location (time-zone use #1 in the design)
        var tz = TimeZoneInfo.FindSystemTimeZoneById(loc.IanaTimezone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, tz).DateTime);
        var from = d.EffectiveFrom ?? today;
        if (from < today) throw new ValidationException("EffectiveFrom cannot be in the past: history is append-only and past alerts already reference older versions");

        var req = new RoomRequirement
        {
            RoomId = roomId, MinTempC = d.MinTempC, MaxTempC = d.MaxTempC, MinHumidity = d.MinHumidity, MaxHumidity = d.MaxHumidity,
            AmbientMinC = d.AmbientMinC, AmbientMaxC = d.AmbientMaxC, EffectiveFrom = from, CreatedBy = userId
        };
        var warnings = await requirements.ProductsOutOfBandAsync(roomId, req);   // proposed rule: warn, do not block
        req.Id = await requirements.InsertAsync(req);   // duplicate effective_from -> ConflictException (409)
        req.CreatedAt = clock.UtcNow;
        return new RequirementCreatedDto(req, warnings);
    }

    // ---------- products ----------
    public Task<IReadOnlyList<Product>> ListProducts() => products.ListAsync();
    public async Task<Product> GetProduct(int id) => await products.GetAsync(id) ?? throw new NotFoundException($"Product {id} not found");
    public async Task<Product> CreateProduct(ProductDto d)
    { var p = MapProduct(new Product(), d); p.Id = await products.InsertAsync(p); return p; }
    public async Task<Product> UpdateProduct(int id, ProductDto d)
    { var p = MapProduct(await GetProduct(id), d); await products.UpdateAsync(p); return p; }
    static Product MapProduct(Product p, ProductDto d)
    {
        if (d.MinTempC >= d.MaxTempC) throw new ValidationException("MinTempC must be below MaxTempC");
        if (d.MinHumidity > d.MaxHumidity || d.MinHumidity < 0 || d.MaxHumidity > 100) throw new ValidationException("Humidity band must be within 0..100 and min <= max");
        p.Name = d.Name.Trim(); p.Unit = d.Unit.Trim(); p.MinTempC = d.MinTempC; p.MaxTempC = d.MaxTempC;
        p.MinHumidity = d.MinHumidity; p.MaxHumidity = d.MaxHumidity; p.IsActive = d.IsActive;
        return p;
    }
}
