using System.Security.Claims;

namespace ColdWatch.Api.Controllers;

internal static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal user, out int userId)
    {
        var raw = user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out userId);
    }

    public static bool HasLocationAccess(this ClaimsPrincipal user, int locationId) =>
        user.IsInRole("Admin") || HasIntClaim(user, "locationId", locationId);

    public static bool HasRoomAccess(this ClaimsPrincipal user, int locationId, int roomId) =>
        user.IsInRole("Admin") || HasIntClaim(user, "locationId", locationId) || HasIntClaim(user, "roomId", roomId);

    /// <summary>Location ids from the token. Empty for Admin, who is not limited.</summary>
    public static IReadOnlyCollection<int> LocationIds(this ClaimsPrincipal user) =>
        user.FindAll("locationId")
            .Select(c => int.TryParse(c.Value, out var v) ? v : -1)
            .Where(v => v > 0)
            .ToList();

    private static bool HasIntClaim(ClaimsPrincipal user, string claimType, int target) =>
        user.FindAll(claimType).Any(c => int.TryParse(c.Value, out var value) && value == target);
}
