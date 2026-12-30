using ColdWatch.Application.Alerts.Dtos;
using ColdWatch.Application.Common.Models;

namespace ColdWatch.Application.Alerts.Interfaces;

/// <summary>Read side of alerts (Piece 7). Writes belong to the rule engine / lifecycle (Piece 6).</summary>
public interface IAlertQueryRepository
{
    Task<PagedResult<AlertListItemDto>> QueryAsync(
        AlertQuery query,
        AlertAccessScope scope,
        DateTimeOffset overdueBefore,
        CancellationToken ct = default);

    Task<AlertDetailDto?> GetDetailAsync(
        long id,
        DateTimeOffset overdueBefore,
        CancellationToken ct = default);

    /// <summary>The location of the alert's room, or null when the alert does not exist.</summary>
    Task<int?> GetLocationIdAsync(long id, CancellationToken ct = default);
}