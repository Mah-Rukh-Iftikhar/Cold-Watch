using ColdWatch.Application.MasterData.Dtos;
using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.MasterData.Interfaces;

public interface ILocationRepository
{
    Task<IReadOnlyList<Location>> ListAsync(bool activeOnly = false);
    Task<Location?> GetAsync(int id);
    Task<int> InsertAsync(Location l);
    Task<bool> UpdateAsync(Location l);
}

public interface IStorageRoomRepository
{
    Task<IReadOnlyList<StorageRoom>> ListAsync(int? locationId);
    Task<StorageRoom?> GetAsync(int id);
    Task<int> InsertAsync(StorageRoom r);
    Task<bool> UpdateAsync(StorageRoom r);
}

public interface IRoomRequirementRepository
{
    Task<IReadOnlyList<RoomRequirement>> HistoryAsync(int roomId);
    /// <summary>Version in force at the given instant, using the room's LOCAL date.</summary>
    Task<RoomRequirement?> GetEffectiveAsync(int roomId, DateTimeOffset at);
    Task<int> InsertAsync(RoomRequirement r);
    Task<IReadOnlyList<OutOfBandProductDto>> ProductsOutOfBandAsync(int roomId, RoomRequirement candidate);
}

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> ListAsync(bool activeOnly = false);
    Task<Product?> GetAsync(int id);
    Task<int> InsertAsync(Product p);
    Task<bool> UpdateAsync(Product p);
}
