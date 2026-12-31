using ColdWatch.Application.Common.Models;
using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.Stock.Dtos;

public record MovementRequestDto(int RoomId, int ProductId, decimal Quantity, string Direction, DateTimeOffset? OccurredAt, string? Note);
public record RoomStockDto(int RoomId, DateTimeOffset AsOf, IReadOnlyList<StockBalance> Balances, PagedResult<StockMovement> Movements);
