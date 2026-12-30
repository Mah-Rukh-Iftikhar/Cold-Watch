using ColdWatch.Application.Auth.Dtos;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;

namespace ColdWatch.Application.Auth.Interfaces;

public interface IUserRepository
{
    Task<AppUser?> GetByUsernameAsync(string username, CancellationToken ct = default);

    /// <summary>Every location the user may see: direct location scopes plus all locations of a scoped region.
    /// </summary>
    Task<IReadOnlyList<int>> GetAllowedLocationIdsAsync(int userId, CancellationToken ct = default);

    Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct = default);

    Task<UserDto> CreateAsync(string username, string passwordHash, RoleType role,
        int? locationId, string? region, CancellationToken ct = default);
}