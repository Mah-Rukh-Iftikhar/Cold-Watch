using ColdWatch.Application.Alerts.Dtos;
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Common.Models;
using ColdWatch.Domain.Exceptions;

namespace ColdWatch.Application.Alerts.Services;

public sealed class AlertQueryService(IAlertQueryRepository repository, IClock clock)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public static readonly TimeSpan OverdueAfter = TimeSpan.FromMinutes(15);

    public Task<PagedResult<AlertListItemDto>> ListAsync(
        AlertQuery q,
        AlertAccessScope scope,
        CancellationToken ct = default)
    {
        if (q.Page < 1) q.Page = 1;
        if (q.PageSize < 1) q.PageSize = DefaultPageSize;
        if (q.PageSize > MaxPageSize) q.PageSize = MaxPageSize;

        if (q.From is not null && q.To is not null && q.From > q.To)
            throw new ValidationException("'from' must be before 'to'.");

        // Asking for a location you do not own is refused; otherwise results are always cut to your scope.
        if (q.LocationId is not null && !scope.CanSee(q.LocationId.Value))
            throw new ForbiddenScopeException($"Access to location {q.LocationId} is forbidden.");

        return repository.QueryAsync(q, scope, OverdueBefore(), ct);
    }

    public async Task<AlertDetailDto> GetAsync(
        long id,
        AlertAccessScope scope,
        CancellationToken ct = default)
    {
        await EnsureCanSeeAsync(id, scope, ct);

        return await repository.GetDetailAsync(id, OverdueBefore(), ct)
               ?? throw new NotFoundException($"Alert {id} was not found.");
    }

    /// <summary>404 if the alert does not exist, 403 if it is outside the caller's site or region.</summary>
    public async Task EnsureCanSeeAsync(
        long id,
        AlertAccessScope scope,
        CancellationToken ct = default)
    {
        var locationId = await repository.GetLocationIdAsync(id, ct)
                         ?? throw new NotFoundException($"Alert {id} was not found.");

        if (!scope.CanSee(locationId))
            throw new ForbiddenScopeException($"Access to alert {id} is forbidden.");
    }

    private DateTimeOffset OverdueBefore() => clock.UtcNow - OverdueAfter;
}