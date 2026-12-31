using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Alerts.Services;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Exceptions;
using Dapper;

namespace ColdWatch.Infrastructure.Alerts;

/// <summary>
/// TEMPORARY stand-in for Rabbia's AlertLifecycleService (Piece 6), so the Piece 7 endpoints work today.
/// It is registered with TryAdd, so as soon as Rabbia registers her own IAlertLifecycleService, hers is used
/// and this class can be deleted.
/// </summary>
public sealed class InterimAlertLifecycleService(IUnitOfWork uow, IClock clock)
    : IAlertLifecycleService
{
    public async Task AcknowledgeAlertAsync(
        long alertId,
        int userId,
        string? note,
        CancellationToken ct = default)
    {
        await uow.BeginTransactionAsync(ct);

        try
        {
            var state = await LockAndGetStateAsync(alertId, ct);

            if (state == "Resolved")
                throw new DomainRuleViolationException(
                    $"Alert {alertId} is already resolved and cannot be acknowledged.");

            if (state == "Acknowledged")
                throw new ConflictException(
                    $"Alert {alertId} is already acknowledged.");

            var now = clock.UtcNow.UtcDateTime;

            await ExecAsync(
                "UPDATE alert SET state = 'Acknowledged', updated_at = @now WHERE id = @alertId;",
                new { alertId, now },
                ct);

            await ExecAsync("""
                INSERT INTO alert_acknowledgement (alert_id, user_id, acknowledged_at, note)
                VALUES (@alertId, @userId, @now, @note);
                """,
                new { alertId, userId, now, note },
                ct);

            await AddEventAsync(alertId, "Acknowledged", userId, now, new { note }, ct);

            await uow.CommitAsync(ct);
        }
        catch
        {
            await uow.RollbackAsync(ct);
            throw;
        }
    }

    public async Task ResolveAlertAsync(
        long alertId,
        int userId,
        string? overrideReason,
        CancellationToken ct = default)
    {
        await uow.BeginTransactionAsync(ct);

        try
        {
            var row = await uow.Connection.QuerySingleOrDefaultAsync<ResolveRow>(
                new CommandDefinition("""
                    SELECT a.state, ar.condition, ar.threshold_margin,
                           rr.ambient_min_c, rr.ambient_max_c,
                           rr.min_humidity, rr.max_humidity,
                           w.temperature_c AS latest_temperature_c,
                           w.humidity_pct AS latest_humidity_pct
                    FROM alert a
                    JOIN alert_rule ar ON ar.id = a.rule_id
                    JOIN storage_room r ON r.id = a.room_id
                    LEFT JOIN room_requirement rr ON rr.id = a.room_requirement_id
                    LEFT JOIN LATERAL (
                        SELECT temperature_c, humidity_pct
                        FROM weather_reading
                        WHERE location_id = r.location_id
                          AND kind = 'Observation'
                        ORDER BY applies_at DESC, fetched_at DESC
                        LIMIT 1
                    ) w ON TRUE
                    WHERE a.id = @alertId
                    FOR UPDATE OF a;
                    """,
                    new { alertId },
                    uow.Transaction,
                    cancellationToken: ct))
                ?? throw new NotFoundException($"Alert {alertId} was not found.");

            if (row.State == "Resolved")
                throw new DomainRuleViolationException(
                    $"Alert {alertId} is already resolved.");

            var isOverride = !string.IsNullOrWhiteSpace(overrideReason);

            if (!isOverride && AlertResolveRules.IsStillOutOfRange(
                    row.Condition,
                    row.ThresholdMargin,
                    row.AmbientMinC,
                    row.AmbientMaxC,
                    row.LatestTemperatureC,
                    row.MinHumidity,
                    row.MaxHumidity,
                    row.LatestHumidityPct))
            {
                throw new DomainRuleViolationException(
                    "The latest reading is still out of range. A Regional Manager can resolve it with an override reason.");
            }

            var now = clock.UtcNow.UtcDateTime;

            var reason = isOverride
                ? $"Override: {overrideReason!.Trim()}"
                : "ManuallyResolved";

            await ExecAsync("""
                UPDATE alert
                SET state = 'Resolved',
                    resolved_at = @now,
                    updated_at = @now,
                    resolution_reason = @reason
                WHERE id = @alertId;
                """,
                new { alertId, now, reason },
                ct);

            await AddEventAsync(alertId, "Resolved", userId, now, new { reason }, ct);

            await uow.CommitAsync(ct);
        }
        catch
        {
            await uow.RollbackAsync(ct);
            throw;
        }
    }

    // FOR UPDATE locks the row so two people clicking at the same moment cannot both change it.
    private async Task<string> LockAndGetStateAsync(long alertId, CancellationToken ct) =>
        await uow.Connection.QuerySingleOrDefaultAsync<string>(
            new CommandDefinition(
                "SELECT state FROM alert WHERE id = @alertId FOR UPDATE;",
                new { alertId },
                uow.Transaction,
                cancellationToken: ct))
        ?? throw new NotFoundException($"Alert {alertId} was not found.");

    private Task ExecAsync(string sql, object args, CancellationToken ct) =>
        uow.Connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                args,
                uow.Transaction,
                cancellationToken: ct));

    private Task AddEventAsync(
        long alertId,
        string type,
        int userId,
        DateTime now,
        object payload,
        CancellationToken ct) =>
        ExecAsync("""
            INSERT INTO alert_event (alert_id, event_type, occurred_at, actor_user_id, payload)
            VALUES (@alertId, @type, @now, @userId, CAST(@payload AS jsonb));
            """,
            new
            {
                alertId,
                type,
                now,
                userId,
                payload = System.Text.Json.JsonSerializer.Serialize(payload)
            },
            ct);

    private sealed class ResolveRow
    {
        public string State { get; set; } = "";
        public string Condition { get; set; } = "";
        public decimal ThresholdMargin { get; set; }
        public decimal? AmbientMinC { get; set; }
        public decimal? AmbientMaxC { get; set; }
        public decimal? MinHumidity { get; set; }
        public decimal? MaxHumidity { get; set; }
        public decimal? LatestTemperatureC { get; set; }
        public decimal? LatestHumidityPct { get; set; }
    }
}