using ColdWatch.Application.Auth.Dtos;
using ColdWatch.Application.Auth.Interfaces;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;

namespace ColdWatch.Application.Auth.Services;

public sealed class UserService(IUserRepository users, IPasswordHasher hasher)
{
    public Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct = default) => users.ListAsync(ct);

    public Task<UserDto> CreateAsync(CreateUserRequest r, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(r.Username) || r.Username.Trim().Length < 3)
            errors["username"] = ["Username must be at least 3 characters."];

        if (string.IsNullOrWhiteSpace(r.Password) || r.Password.Length < 8)
            errors["password"] = ["Password must be at least 8 characters."];

        if (r.Role == RoleType.Operator && r.LocationId is null)
            errors["locationId"] = ["An Operator must be assigned to one location (site)."];

        if (r.Role == RoleType.RegionalManager && string.IsNullOrWhiteSpace(r.Region))
            errors["region"] = ["A Regional Manager must be assigned to a region."];

        if (errors.Count > 0)
            throw new ValidationException("The user could not be created.", errors);

        // Only keep the scope that matches the role; an Admin gets no scope row.
        int? locationId = r.Role == RoleType.Operator ? r.LocationId : null;
        string? region = r.Role == RoleType.RegionalManager ? r.Region!.Trim() : null;

        return users.CreateAsync(r.Username.Trim(), hasher.Hash(r.Password), r.Role, locationId, region, ct);
    }
}