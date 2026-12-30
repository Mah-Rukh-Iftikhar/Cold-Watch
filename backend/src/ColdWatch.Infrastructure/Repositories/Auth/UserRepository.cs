using ColdWatch.Application.Auth.Dtos;
using ColdWatch.Application.Auth.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;
using Dapper;
using Npgsql;

namespace ColdWatch.Infrastructure.Repositories.Auth;

public sealed class UserRepository(IDbConnectionFactory factory, IUnitOfWork uow) : IUserRepository
{
    public async Task<AppUser?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        const string sql = """
            SELECT u.id, u.public_id, u.username, u.password_hash, r.name AS role, u.is_active, u.created_at
            FROM app_user u
            JOIN role r ON r.id = u.role_id
            WHERE lower(u.username) = lower(@username);
            """;

        using var db = await factory.CreateOpenConnectionAsync(ct);

        return await db.QuerySingleOrDefaultAsync<AppUser>(
            new CommandDefinition(sql, new { username }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<int>> GetAllowedLocationIdsAsync(int userId, CancellationToken ct = default)
    {
        // A scope row is either one location (Operator) or a whole region (Regional Manager).
        const string sql = """
            SELECT DISTINCT l.id
            FROM user_scope s
            JOIN location l ON l.id = s.location_id OR (s.location_id IS NULL AND l.region = s.region)
            WHERE s.user_id = @userId
            ORDER BY l.id;
            """;

        using var db = await factory.CreateOpenConnectionAsync(ct);

        return (await db.QueryAsync<int>(
            new CommandDefinition(sql, new { userId }, cancellationToken: ct))).AsList();
    }

    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT u.id, u.public_id, u.username, r.name AS role, u.is_active,
                   s.location_id, s.region
            FROM app_user u
            JOIN role r ON r.id = u.role_id
            LEFT JOIN LATERAL (SELECT location_id, region FROM user_scope
                               WHERE user_id = u.id ORDER BY id LIMIT 1) s ON TRUE
            ORDER BY u.username;
            """;

        using var db = await factory.CreateOpenConnectionAsync(ct);

        var rows = await db.QueryAsync<UserRow>(
            new CommandDefinition(sql, cancellationToken: ct));

        return rows.Select(r => new UserDto(
            r.Id,
            r.PublicId,
            r.Username,
            r.Role,
            r.IsActive,
            r.LocationId,
            r.Region)).ToList();
    }

    public async Task<UserDto> CreateAsync(
        string username,
        string passwordHash,
        RoleType role,
        int? locationId,
        string? region,
        CancellationToken ct = default)
    {
        // Two inserts (user + scope) must succeed or fail together, so use one transaction.
        await uow.BeginTransactionAsync(ct);

        try
        {
            var created = await uow.Connection.QuerySingleAsync<(int Id, Guid PublicId)>(
                new CommandDefinition("""
                    INSERT INTO app_user (username, password_hash, role_id)
                    VALUES (@username, @passwordHash, (SELECT id FROM role WHERE name = @role))
                    RETURNING id, public_id;
                    """,
                    new { username, passwordHash, role = role.ToString() },
                    uow.Transaction,
                    cancellationToken: ct));

            if (locationId is not null || region is not null)
            {
                await uow.Connection.ExecuteAsync(
                    new CommandDefinition("""
                        INSERT INTO user_scope (user_id, location_id, region)
                        VALUES (@userId, @locationId, @region);
                        """,
                        new { userId = created.Id, locationId, region },
                        uow.Transaction,
                        cancellationToken: ct));
            }

            await uow.CommitAsync(ct);

            return new UserDto(created.Id, created.PublicId, username, role, true, locationId, region);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await uow.RollbackAsync(ct);
            throw new ConflictException($"Username '{username}' is already taken.");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            await uow.RollbackAsync(ct);
            throw new NotFoundException($"Location {locationId} was not found.");
        }
        catch
        {
            await uow.RollbackAsync(ct);
            throw;
        }
    }

    // Dapper fills this simple class; we then copy it into the public DTO.
    private sealed class UserRow
    {
        public int Id { get; set; }
        public Guid PublicId { get; set; }
        public string Username { get; set; } = "";
        public RoleType Role { get; set; }
        public bool IsActive { get; set; }
        public int? LocationId { get; set; }
        public string? Region { get; set; }
    }
}