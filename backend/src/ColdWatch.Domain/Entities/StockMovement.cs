using ColdWatch.Domain.Enums;

namespace ColdWatch.Domain.Entities;

public class StockMovement
{
    public long Id { get; set; }
    public int RoomId { get; set; }
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public string Direction { get; set; } = nameof(StockMovementDirection.In);
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public int RecordedBy { get; set; }
    public string? Note { get; set; }
}

public class StockBalance
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal OnHand { get; set; }
}
