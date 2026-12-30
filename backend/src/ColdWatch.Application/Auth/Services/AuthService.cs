using ColdWatch.Application.Auth.Dtos;
using ColdWatch.Application.Auth.Interfaces;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;

namespace ColdWatch.Application.Auth.Services;

public sealed class AuthService(
    IUserRepository users,
    IPasswordHasher hasher,
    IJwtTokenService tokens)
{
    public const int TokenMinutes = 30;

    /// <summary>Returns null when the username or password is wrong (the controller turns that into 401).
    /// </summary>
    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            throw new ValidationException("Username and password are required.");

        var user = await users.GetByUsernameAsync(request.Username.Trim(), ct);
        if (user is null || !user.IsActive || !hasher.Verify(request.Password, user.PasswordHash))
            return null; // same answer for "no such user" and "wrong password"

        // Admin sees everything, so it needs no location claims.
        var locationIds = user.Role == RoleType.Admin
            ? []
            : await users.GetAllowedLocationIdsAsync(user.Id, ct);

        var token = tokens.GenerateToken(user.Id, user.Role, locationIds);
        return new LoginResponse(token, TokenMinutes, user.Username, user.Role);
    }
}