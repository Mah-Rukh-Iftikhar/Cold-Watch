
using ColdWatch.Domain.Enums;

namespace ColdWatch.Application.Auth.Dtos;

public sealed record LoginRequest(string Username, string Password);

public sealed record LoginResponse(string Token, int ExpiresInMinutes, string Username, RoleType Role);

public sealed record UserDto(
    int Id,
    Guid PublicId,
    string Username,
    RoleType Role,
    bool IsActive,
    int? LocationId,
    string? Region);

public sealed record CreateUserRequest(
    string Username,
    string Password,
    RoleType Role,
    int? LocationId,
    string? Region);
