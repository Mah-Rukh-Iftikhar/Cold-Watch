using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.MasterData.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Exceptions;
using Dapper;
using Npgsql;

namespace ColdWatch.Infrastructure.Repositories.MasterData;

public class StorageRoomRepository(IDbConnectionFactory f) : IStorageRoomRepository
{
    const string Cols = "id, name, location_id, capacity, capacity_unit, status";
    public async Task<IReadOnlyList<StorageRoom>> ListAsync(int? locationId)
    {
        using var c = await f.CreateOpenConnectionAsync();
        return (await c.QueryAsync<StorageRoom>($"SELECT {Cols} FROM storage_room WHERE (@locationId IS NULL OR location_id=@locationId) ORDER BY name", new { locationId })).AsList();
    }
    public async Task<StorageRoom?> GetAsync(int id)
    { using var c = await f.CreateOpenConnectionAsync(); return await c.QuerySingleOrDefaultAsync<StorageRoom>($"SELECT {Cols} FROM storage_room WHERE id=@id", new { id }); }

    public async Task<int> InsertAsync(StorageRoom r)
    {
        using var c = await f.CreateOpenConnectionAsync();
        try
        {
            return await c.ExecuteScalarAsync<int>(@"INSERT INTO storage_room (name,location_id,capacity,capacity_unit,status)
              VALUES (@Name,@LocationId,@Capacity,@CapacityUnit,@Status) RETURNING id", r);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new ConflictException($"A room named '{r.Name}' already exists at that location"); }
    }
    public async Task<bool> UpdateAsync(StorageRoom r)
    {
        using var c = await f.CreateOpenConnectionAsync();
        try
        {
            return await c.ExecuteAsync(@"UPDATE storage_room SET name=@Name, location_id=@LocationId, capacity=@Capacity,
              capacity_unit=@CapacityUnit, status=@Status WHERE id=@Id", r) == 1;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new ConflictException($"A room named '{r.Name}' already exists at that location"); }
    }
}
