using ColdWatch.Domain.Enums;

namespace ColdWatch.Domain.Entities;

public class StorageRoom
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int LocationId { get; set; }
    public decimal Capacity { get; set; }
    public string CapacityUnit { get; set; } = "kg";
    public string Status { get; set; } = nameof(RoomStatus.Operational);
}
