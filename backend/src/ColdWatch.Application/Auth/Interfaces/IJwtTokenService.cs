using ColdWatch.Domain.Enums;

namespace ColdWatch.Application.Auth.Interfaces;

public interface IJwtTokenService
{
    string GenerateToken(
        int userId,
        RoleType role,
        IEnumerable<int>? locationIds = null,
        IEnumerable<int>? roomIds = null);
}
