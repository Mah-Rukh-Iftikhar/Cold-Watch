using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Common.Models;
using ColdWatch.Application.MasterData.Interfaces;
using ColdWatch.Application.Stock.Dtos;
using ColdWatch.Application.Stock.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;

namespace ColdWatch.Application.Stock.Services;

public class StockService(IStockMovementRepository stock, IStorageRoomRepository rooms, IProductRepository products,
    IRoomRequirementRepository requirements, IUnitOfWork uow, IClock clock)
{
    static readonly DateTimeOffset Far = new(9000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public async Task<StockMovement> RecordAsync(MovementRequestDto d, int userId)
    {
        if (d.Quantity <= 0) throw new ValidationException("Quantity must be greater than zero");
        if (!Enum.TryParse<StockMovementDirection>(d.Direction, ignoreCase: true, out var dir)) throw new ValidationException("Direction must be 'In' or 'Out'");

        var now = clock.UtcNow;
        var at = d.OccurredAt ?? now;
        if (at > now.AddMinutes(5)) throw new ValidationException("OccurredAt cannot be in the future");

        var room = await rooms.GetAsync(d.RoomId) ?? throw new NotFoundException($"Room {d.RoomId} not found");
        var product = await products.GetAsync(d.ProductId) ?? throw new NotFoundException($"Product {d.ProductId} not found");
        if (!product.IsActive) throw new DomainRuleViolationException($"Product '{product.Name}' is inactive");

        await uow.BeginTransactionAsync();
        try
        {
            // Serialise all movements for this room+product so two people cannot both remove the last pallet.
            await stock.LockRoomProductAsync(d.RoomId, d.ProductId);

            if (dir == StockMovementDirection.In)
            {
                if (room.Status != nameof(RoomStatus.Operational))
                    throw new DomainRuleViolationException($"Room '{room.Name}' is {room.Status}; stock can only be received into an Operational room");

                var req = await requirements.GetEffectiveAsync(d.RoomId, at)
                          ?? throw new DomainRuleViolationException("Room has no requirement version in force at that time");
                if (!req.FitsInside(product))
                    throw new DomainRuleViolationException(
                        $"'{product.Name}' needs {product.MinTempC}..{product.MaxTempC} C and {product.MinHumidity}..{product.MaxHumidity} % humidity, " +
                        $"but room '{room.Name}' runs {req.MinTempC}..{req.MaxTempC} C and {req.MinHumidity}..{req.MaxHumidity} %");

                if (!string.Equals(product.Unit, room.CapacityUnit, StringComparison.OrdinalIgnoreCase))
                    throw new DomainRuleViolationException(
                        $"Unit mismatch: product '{product.Name}' uses '{product.Unit}', but room '{room.Name}' capacity is measured in '{room.CapacityUnit}'");

                // Serialize all In checks for this room so concurrent deliveries of different products cannot overflow capacity.
                await stock.LockRoomAsync(d.RoomId);
                var total = await stock.RoomTotalAsync(d.RoomId, Far);
                if (total + d.Quantity > room.Capacity)
                    throw new DomainRuleViolationException($"Capacity exceeded: room holds {total} of {room.Capacity} {room.CapacityUnit}, cannot add {d.Quantity}");
            }
            else
            {
                // Strict rule: after this Out is placed at its occurred_at, the running balance must stay >= 0
                // at EVERY later point in time (so a back-dated Out cannot break a later balance).
                var lowest = await stock.MinBalanceIfOutInsertedAsync(d.RoomId, d.ProductId, at, d.Quantity);
                if (lowest < 0)
                {
                    var avail = await stock.BalanceAsync(d.RoomId, d.ProductId, Far);
                    throw new DomainRuleViolationException($"Insufficient stock: removing {d.Quantity} {product.Unit} at that time would make the balance {lowest} at some point (available now: {avail})");
                }
            }

            var m = new StockMovement
            {
                RoomId = d.RoomId, ProductId = d.ProductId, Quantity = d.Quantity, Direction = dir.ToString(),
                OccurredAt = at, RecordedAt = now, RecordedBy = userId, Note = d.Note
            };
            m.Id = await stock.InsertAsync(m);
            await uow.CommitAsync();
            return m;
        }
        catch { await uow.RollbackAsync(); throw; }
    }

    public async Task<RoomStockDto> GetRoomStockAsync(int roomId, DateTimeOffset? asOf, int page = 1, int pageSize = 50)
    {
        _ = await rooms.GetAsync(roomId) ?? throw new NotFoundException($"Room {roomId} not found");
        var when = asOf ?? clock.UtcNow;
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 200);
        var offset = (safePage - 1) * safePageSize;
        var balances = await stock.BalancesAsync(roomId, when);
        var total = await stock.CountMovementsAsync(roomId, when);
        var movements = await stock.MovementsAsync(roomId, when, safePageSize, offset);
        return new RoomStockDto(roomId, when, balances, new PagedResult<StockMovement>(movements, safePage, safePageSize, total));
    }
}
