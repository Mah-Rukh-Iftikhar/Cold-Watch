using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.MasterData.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Exceptions;
using Dapper;
using Npgsql;

namespace ColdWatch.Infrastructure.Repositories.MasterData;

public class LocationRepository(IDbConnectionFactory f) : ILocationRepository
{
    const string Cols = "id, name, latitude, longitude, provider_key, iana_timezone, region, is_active";
    public async Task<IReadOnlyList<Location>> ListAsync(bool activeOnly = false)
    {
        using var c = await f.CreateOpenConnectionAsync();
        return (await c.QueryAsync<Location>($"SELECT {Cols} FROM location WHERE (@activeOnly = false OR is_active) ORDER BY name", new { activeOnly })).AsList();
    }
    public async Task<Location?> GetAsync(int id)
    { using var c = await f.CreateOpenConnectionAsync(); return await c.QuerySingleOrDefaultAsync<Location>($"SELECT {Cols} FROM location WHERE id=@id", new { id }); }

    public async Task<int> InsertAsync(Location l)
    {
        using var c = await f.CreateOpenConnectionAsync();
        try
        {
            return await c.ExecuteScalarAsync<int>(@"INSERT INTO location (name,latitude,longitude,provider_key,iana_timezone,region,is_active)
              VALUES (@Name,@Latitude,@Longitude,@ProviderKey,@IanaTimezone,@Region,@IsActive) RETURNING id", l);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new ConflictException($"Location '{l.Name}' already exists"); }
    }
    public async Task<bool> UpdateAsync(Location l)
    {
        using var c = await f.CreateOpenConnectionAsync();
        try
        {
            return await c.ExecuteAsync(@"UPDATE location SET name=@Name, latitude=@Latitude, longitude=@Longitude, provider_key=@ProviderKey,
              iana_timezone=@IanaTimezone, region=@Region, is_active=@IsActive WHERE id=@Id", l) == 1;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new ConflictException($"Location '{l.Name}' already exists"); }
    }
}
