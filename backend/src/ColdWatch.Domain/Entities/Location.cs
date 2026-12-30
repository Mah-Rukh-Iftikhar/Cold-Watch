namespace ColdWatch.Domain.Entities;

public class Location
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public string ProviderKey { get; set; } = "";
    public string IanaTimezone { get; set; } = "Asia/Karachi";
    public string Region { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
