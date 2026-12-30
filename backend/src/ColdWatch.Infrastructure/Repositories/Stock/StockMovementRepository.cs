using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Stock.Interfaces;
using ColdWatch.Domain.Entities;
using Dapper;
namespace ColdWatch.Infrastructure.Repositories.Stock;

/// <summary>Write-path methods run on the IUnitOfWork connection/transaction so the advisory lock lives for the whole transaction.</summary>
public class StockMovementRepository(IUnitOfWork uow, IDbConnectionFactory f) : IStockMovementRepository
{
    const string SignedQty = "CASE m.direction WHEN 'In' THEN m.quantity ELSE -m.quantity END";

    public Task LockRoomAsync(int roomId) =>
        uow.Connection.ExecuteAsync("SELECT pg_advisory_xact_lock(@roomId, 0)", new { roomId }, uow.Transaction);

    public Task LockRoomProductAsync(int roomId, int productId) =>
        uow.Connection.ExecuteAsync("SELECT pg_advisory_xact_lock(@roomId, @productId)", new { roomId, productId }, uow.Transaction);

    // Tested in tests/stock_and_schema_tests.sql (T10) and tests/concurrency_test.sh.
    public async Task<decimal> MinBalanceIfOutInsertedAsync(int roomId, int productId, DateTimeOffset at, decimal qty) =>
        await uow.Connection.ExecuteScalarAsync<decimal>(@"
            WITH ev AS (
              SELECT occurred_at, id, CASE direction WHEN 'In' THEN quantity ELSE -quantity END AS s
              FROM stock_movement WHERE room_id=@roomId AND product_id=@productId
              UNION ALL SELECT @at, 9223372036854775807, -@qty),
            run AS (SELECT occurred_at, SUM(s) OVER (ORDER BY occurred_at, id) AS bal FROM ev)
            SELECT COALESCE(MIN(bal), 0) FROM run WHERE occurred_at >= @at",
            new { roomId, productId, at, qty }, uow.Transaction);

    public async Task<decimal> BalanceAsync(int roomId, int productId, DateTimeOffset asOf) =>
        await uow.Connection.ExecuteScalarAsync<decimal>(
            $"SELECT COALESCE(SUM({SignedQty}),0) FROM stock_movement m WHERE m.room_id=@roomId AND m.product_id=@productId AND m.occurred_at <= @asOf",
            new { roomId, productId, asOf }, uow.Transaction);

    public async Task<decimal> RoomTotalAsync(int roomId, DateTimeOffset asOf) =>
        await uow.Connection.ExecuteScalarAsync<decimal>(
            $"SELECT COALESCE(SUM({SignedQty}),0) FROM stock_movement m WHERE m.room_id=@roomId AND m.occurred_at <= @asOf",
            new { roomId, asOf }, uow.Transaction);

    public async Task<long> InsertAsync(StockMovement m) =>
        await uow.Connection.ExecuteScalarAsync<long>(@"INSERT INTO stock_movement (room_id,product_id,quantity,direction,occurred_at,recorded_at,recorded_by,note)
            VALUES (@RoomId,@ProductId,@Quantity,@Direction,@OccurredAt,@RecordedAt,@RecordedBy,@Note) RETURNING id", m, uow.Transaction);

    // Tested in tests/stock_and_schema_tests.sql (T2): balance at any moment, derived from movements only.
    public async Task<IReadOnlyList<StockBalance>> BalancesAsync(int roomId, DateTimeOffset asOf)
    {
        using var c = await f.CreateOpenConnectionAsync();
        return (await c.QueryAsync<StockBalance>($@"
            SELECT p.id AS product_id, p.name AS product_name, p.unit, SUM({SignedQty}) AS on_hand
            FROM stock_movement m JOIN product p ON p.id = m.product_id
            WHERE m.room_id=@roomId AND m.occurred_at <= @asOf
            GROUP BY p.id, p.name, p.unit
            HAVING SUM({SignedQty}) <> 0
            ORDER BY p.name", new { roomId, asOf })).AsList();
    }

    public async Task<int> CountMovementsAsync(int roomId, DateTimeOffset asOf)
    {
        using var c = await f.CreateOpenConnectionAsync();
        return await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM stock_movement WHERE room_id=@roomId AND occurred_at <= @asOf",
            new { roomId, asOf });
    }

    public async Task<IReadOnlyList<StockMovement>> MovementsAsync(int roomId, DateTimeOffset asOf, int limit, int offset)
    {
        using var c = await f.CreateOpenConnectionAsync();
        return (await c.QueryAsync<StockMovement>(@"
            SELECT id, room_id, product_id, quantity, direction, occurred_at, recorded_at, recorded_by, note
            FROM stock_movement WHERE room_id=@roomId AND occurred_at <= @asOf
            ORDER BY occurred_at DESC, id DESC LIMIT @limit OFFSET @offset", new { roomId, asOf, limit, offset })).AsList();
    }
}
