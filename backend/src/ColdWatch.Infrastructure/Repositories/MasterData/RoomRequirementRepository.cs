using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.MasterData.Dtos;
using ColdWatch.Application.MasterData.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Exceptions;
using Dapper;
using Npgsql;

namespace ColdWatch.Infrastructure.Repositories.MasterData;

public class RoomRequirementRepository(IDbConnectionFactory f) : IRoomRequirementRepository
{
    const string Cols = @"id, room_id, min_temp_c, max_temp_c, min_humidity, max_humidity, ambient_min_c, ambient_max_c,
                          effective_from, created_by, created_at";

    public async Task<IReadOnlyList<RoomRequirement>> HistoryAsync(int roomId)
    {
        using var c = await f.CreateOpenConnectionAsync();
        return (await c.QueryAsync<RoomRequirement>($"SELECT {Cols} FROM room_requirement WHERE room_id=@roomId ORDER BY effective_from DESC", new { roomId })).AsList();
    }

    // Local date at the room's location decides which version applies (time zone use #1).
    public async Task<RoomRequirement?> GetEffectiveAsync(int roomId, DateTimeOffset at)
    {
        using var c = await f.CreateOpenConnectionAsync();
        return await c.QueryFirstOrDefaultAsync<RoomRequirement>(@"
            SELECT rr.id, rr.room_id, rr.min_temp_c, rr.max_temp_c, rr.min_humidity, rr.max_humidity, rr.ambient_min_c, rr.ambient_max_c,
                   rr.effective_from, rr.created_by, rr.created_at
            FROM room_requirement rr
            JOIN storage_room r ON r.id = rr.room_id
            JOIN location l ON l.id = r.location_id
            WHERE rr.room_id=@roomId AND rr.effective_from <= (@at AT TIME ZONE l.iana_timezone)::date
            ORDER BY rr.effective_from DESC LIMIT 1", new { roomId, at });
    }

    public async Task<int> InsertAsync(RoomRequirement r)
    {
        using var c = await f.CreateOpenConnectionAsync();
        try
        {
            return await c.ExecuteScalarAsync<int>(@"INSERT INTO room_requirement
              (room_id,min_temp_c,max_temp_c,min_humidity,max_humidity,ambient_min_c,ambient_max_c,effective_from,created_by)
              VALUES (@RoomId,@MinTempC,@MaxTempC,@MinHumidity,@MaxHumidity,@AmbientMinC,@AmbientMaxC,@EffectiveFrom,@CreatedBy)
              RETURNING id", r);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new ConflictException($"A requirement version with EffectiveFrom {r.EffectiveFrom:yyyy-MM-dd} already exists for this room"); }
    }

    // Tested in tests/stock_and_schema_tests.sql (T6): products with stock > 0 whose band no longer contains the candidate band.
    public async Task<IReadOnlyList<OutOfBandProductDto>> ProductsOutOfBandAsync(int roomId, RoomRequirement q)
    {
        using var c = await f.CreateOpenConnectionAsync();
        return (await c.QueryAsync<OutOfBandProductDto>(@"
            SELECT p.id AS ""ProductId"", p.name AS ""ProductName"",
                   SUM(CASE m.direction WHEN 'In' THEN m.quantity ELSE -m.quantity END) AS ""OnHand""  -- aliased: positional record ctor
            FROM stock_movement m JOIN product p ON p.id = m.product_id
            WHERE m.room_id = @roomId
            GROUP BY p.id, p.name, p.min_temp_c, p.max_temp_c, p.min_humidity, p.max_humidity
            HAVING SUM(CASE m.direction WHEN 'In' THEN m.quantity ELSE -m.quantity END) > 0
               AND NOT (@MinTempC >= p.min_temp_c AND @MaxTempC <= p.max_temp_c
                    AND @MinHumidity >= p.min_humidity AND @MaxHumidity <= p.max_humidity)", new { roomId, q.MinTempC, q.MaxTempC, q.MinHumidity, q.MaxHumidity })).AsList();
    }
}
