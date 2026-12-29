using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ColdWatch.Application.Auth.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace ColdWatch.Infrastructure.Auth;

public sealed class JwtTokenService : IJwtTokenService
{
    private const int DefaultExpiryMinutes = 30;
    private readonly IConfiguration _configuration;
    private readonly IClock _clock;

    public JwtTokenService(IConfiguration configuration, IClock clock)
    {
        _configuration = configuration;
        _clock = clock;
    }

    public string GenerateToken(
        int userId,
        RoleType role,
        IEnumerable<int>? locationIds = null,
        IEnumerable<int>? roomIds = null)
    {
        var jwtSettings = _configuration.GetSection("Jwt");

        var secretKey = jwtSettings["SecretKey"];
        if (string.IsNullOrWhiteSpace(secretKey) || Encoding.UTF8.GetByteCount(secretKey) < 32)
            throw new InvalidOperationException("Jwt:SecretKey must be configured and at least 32 UTF-8 bytes long.");

        var issuer = jwtSettings["Issuer"];
        if (string.IsNullOrWhiteSpace(issuer))
            throw new InvalidOperationException("Jwt:Issuer is not configured.");

        var audience = jwtSettings["Audience"];
        if (string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException("Jwt:Audience is not configured.");

        var expiryMinutes = int.TryParse(jwtSettings["ExpiryMinutes"], out var minutes) && minutes > 0
            ? minutes
            : DefaultExpiryMinutes;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Role, role.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        claims.AddRange((locationIds ?? []).Select(id =>
            new Claim("locationId", id.ToString())));

        claims.AddRange((roomIds ?? []).Select(id =>
            new Claim("roomId", id.ToString())));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var now = _clock.UtcNow.UtcDateTime;
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: now,
            expires: now.AddMinutes(expiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
