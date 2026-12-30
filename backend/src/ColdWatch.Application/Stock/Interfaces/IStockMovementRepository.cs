using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.Stock.Interfaces;

public interface IStockMovementRepository
{
    // The write-path methods run on IUnitOfWork's connection + transaction (see StockService.RecordAsync).
    Task LockRoomAsync(int roomId);                                             // pg_advisory_xact_lock(roomId, 0) for room capacity
    Task LockRoomProductAsync(int roomId, int productId);                       // pg_advisory_xact_lock
    /// <summary>Lowest running balance at or after <paramref name="at"/> if an Out of <paramref name="qty"/> were inserted at <paramref name="at"/>.</summary>
    Task<decimal> MinBalanceIfOutInsertedAsync(int roomId, int productId, DateTimeOffset at, decimal qty);
    Task<decimal> BalanceAsync(int roomId, int productId, DateTimeOffset asOf);
    Task<decimal> RoomTotalAsync(int roomId, DateTimeOffset asOf);              // all products, for the capacity check
    Task<long> InsertAsync(StockMovement m);
    // Reads (no transaction needed)
    Task<IReadOnlyList<StockBalance>> BalancesAsync(int roomId, DateTimeOffset asOf);
    Task<int> CountMovementsAsync(int roomId, DateTimeOffset asOf);
    Task<IReadOnlyList<StockMovement>> MovementsAsync(int roomId, DateTimeOffset asOf, int limit, int offset);
}
