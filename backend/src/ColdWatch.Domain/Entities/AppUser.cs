
using ColdWatch.Domain.Enums;

namespace ColdWatch.Domain.Entities;

public class AppUser
{
    public int Id { get; set; }
    public Guid PublicId { get; set; }
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public RoleType Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}
