namespace ColdWatch.Domain.Entities;

/// <summary>One immutable version. A change is a NEW row with a later EffectiveFrom.</summary>
public class RoomRequirement
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public decimal MinTempC { get; set; }
    public decimal MaxTempC { get; set; }
    public decimal MinHumidity { get; set; }
    public decimal MaxHumidity { get; set; }
    public decimal AmbientMinC { get; set; }   // plant's rated OUTDOOR range (assumption A1)
    public decimal AmbientMaxC { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public int? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Stock-in rule: the room's band must sit INSIDE the product's band.</summary>
    public bool FitsInside(Product p) =>
        MinTempC >= p.MinTempC && MaxTempC <= p.MaxTempC &&
        MinHumidity >= p.MinHumidity && MaxHumidity <= p.MaxHumidity;
}
