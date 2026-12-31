using System.Text.Json;
using ColdWatch.Application.Alerts.Dtos;
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Common.Models;
using Dapper;

namespace ColdWatch.Infrastructure.Repositories.Alerts;

public sealed class AlertQueryRepository(IDbConnectionFactory factory) : IAlertQueryRepository
{
    // Shared SELECT list so the list and the detail return the same alert shape.
    private const string SelectColumns = """
        a.id, a.room_id, r.name AS room_name, r.location_id, l.name AS location_name,
        ar.code AS rule_code, ar.rule_name || ' at ' || r.name AS message,
        a.severity, a.state, a.source_type, a.raised_at, a.updated_at, a.resolved_at, a.repeat_count,
        (a.severity = 'Critical' AND a.state = 'Open' AND a.raised_at <= @overdueBefore) AS is_overdue
        """;

    private const string FromJoins = """
        FROM alert a
        JOIN storage_room r ON r.id = a.room_id
        JOIN location l     ON l.id = r.location_id
        JOIN alert_rule ar ON ar.id = a.rule_id
        """;

    // Every filter is "parameter is NULL OR column matches", so one SQL text serves all combinations.
    private const string Where = """
        WHERE (@isAdmin OR r.location_id = ANY(@locationIds))
          AND (@locationId::int IS NULL OR r.location_id = @locationId)
          AND (@roomId::int IS NULL OR a.room_id = @roomId)
          AND (@severity::text IS NULL OR a.severity = @severity)
          AND (@status::text IS NULL OR a.state = @status)
          AND (@from::timestamptz IS NULL OR a.raised_at >= @from)
          AND (@to::timestamptz IS NULL OR a.raised_at < @to)
          AND (@updatedSince::timestamptz IS NULL OR a.updated_at >= @updatedSince)
        """;

    public async Task<PagedResult<AlertListItemDto>> QueryAsync(
        AlertQuery q,
        AlertAccessScope scope,
        DateTimeOffset overdueBefore,
        CancellationToken ct = default)
    {
        // Normal list: newest first. Polling with updatedSince: oldest change first (Piece 7).
        var orderBy = q.UpdatedSince is null
            ? "ORDER BY a.raised_at DESC, a.id DESC"
            : "ORDER BY a.updated_at ASC, a.id ASC";

        // A plain date such as "2026-12-26" for 'to' means "up to the end of that day".
        var to = q.To is { TimeOfDay.Ticks: 0 } ? q.To.Value.AddDays(1) : q.To;

        var args = new
        {
            isAdmin = scope.IsAdmin,
            locationIds = scope.LocationIds.ToArray(),
            q.LocationId,
            q.RoomId,
            severity = q.Severity?.ToString(),
            status = q.Status?.ToString(),
            from = q.From?.UtcDateTime,
            to = to?.UtcDateTime,
            updatedSince = q.UpdatedSince?.UtcDateTime,
            overdueBefore = overdueBefore.UtcDateTime,
            limit = q.PageSize,
            offset = (q.Page - 1) * q.PageSize
        };

        var sql = $"""
            SELECT COUNT(*) {FromJoins} {Where};
            SELECT {SelectColumns} {FromJoins} {Where} {orderBy} LIMIT @limit OFFSET @offset;
            """;

        using var db = await factory.CreateOpenConnectionAsync(ct);

        using var grid = await db.QueryMultipleAsync(
            new CommandDefinition(sql, args, cancellationToken: ct));

        var total = await grid.ReadSingleAsync<int>();
        var items = (await grid.ReadAsync<AlertListItemDto>()).AsList();

        return new PagedResult<AlertListItemDto>(items, q.Page, q.PageSize, total);
    }

    public async Task<AlertDetailDto?> GetDetailAsync(
        long id,
        DateTimeOffset overdueBefore,
        CancellationToken ct = default)
    {
        var sql = $"""
            SELECT {SelectColumns} {FromJoins} WHERE a.id = @id;

            SELECT a.rule_version, a.threshold_snapshot, a.room_requirement_id, a.resolution_reason,
                   a.rule_snapshot::text AS rule_snapshot_json, a.stock_snapshot::text AS stock_snapshot_json
            FROM alert a WHERE a.id = @id;

            SELECT w.id, w.kind, w.temperature_c, w.humidity_pct, w.applies_at, w.fetched_at
            FROM alert a JOIN weather_reading w ON w.id = a.weather_reading_id
            WHERE a.id = @id;

            SELECT u.username AS by, k.acknowledged_at AS at, k.note
            FROM alert_acknowledgement k JOIN app_user u ON u.id = k.user_id
            WHERE k.alert_id = @id ORDER BY k.acknowledged_at DESC LIMIT 1;

            SELECT e.id, e.event_type, e.occurred_at, u.username AS actor, e.payload::text AS payload_json
            FROM alert_event e LEFT JOIN app_user u ON u.id = e.actor_user_id
            WHERE e.alert_id = @id ORDER BY e.id;
            """;

        using var db = await factory.CreateOpenConnectionAsync(ct);

        using var grid = await db.QueryMultipleAsync(
            new CommandDefinition(sql,
                new { id, overdueBefore = overdueBefore.UtcDateTime },
                cancellationToken: ct));

        var alert = await grid.ReadSingleOrDefaultAsync<AlertDetailDto>();

        if (alert is null)
            return null;

        var extra = await grid.ReadSingleAsync<ExtraRow>();
        var reading = await grid.ReadSingleOrDefaultAsync<ReadingRow>();
        var ack = await grid.ReadSingleOrDefaultAsync<AckRow>();
        var events = await grid.ReadAsync<EventRow>();

        alert.RuleVersion = extra.RuleVersion;
        alert.ThresholdSnapshot = extra.ThresholdSnapshot;
        alert.RoomRequirementId = extra.RoomRequirementId;
        alert.RuleSnapshot = Json(extra.RuleSnapshotJson);
        alert.StockSnapshot = Json(extra.StockSnapshotJson);

        alert.TriggeringReading = reading is null
            ? null
            : new TriggeringReadingDto(
                reading.Id,
                reading.Kind,
                reading.TemperatureC,
                reading.HumidityPct,
                reading.AppliesAt,
                reading.FetchedAt);

        alert.Acknowledgement = ack is null
            ? null
            : new AcknowledgementDto(ack.By, ack.At, ack.Note);

        alert.Resolution = alert.ResolvedAt is null
            ? null
            : new ResolutionDto(alert.ResolvedAt.Value, extra.ResolutionReason);

        alert.Events = events.Select(e => new AlertEventDto(
            e.Id,
            e.EventType,
            e.OccurredAt,
            e.Actor,
            Json(e.PayloadJson))).ToList();

        return alert;
    }

    public async Task<int?> GetLocationIdAsync(long id, CancellationToken ct = default)
    {
        const string sql = """
            SELECT r.location_id
            FROM alert a
            JOIN storage_room r ON r.id = a.room_id
            WHERE a.id = @id;
            """;

        using var db = await factory.CreateOpenConnectionAsync(ct);

        return await db.QuerySingleOrDefaultAsync<int?>(
            new CommandDefinition(sql, new { id }, cancellationToken: ct));
    }

    private static JsonElement Json(string? text) =>
        JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text).RootElement.Clone();

    // Small classes Dapper fills from each SELECT above.
    private sealed class ExtraRow
    {
        public int? RuleVersion { get; set; }
        public decimal? ThresholdSnapshot { get; set; }
        public int? RoomRequirementId { get; set; }
        public string? ResolutionReason { get; set; }
        public string? RuleSnapshotJson { get; set; }
        public string? StockSnapshotJson { get; set; }
    }

    private sealed class ReadingRow
    {
        public long Id { get; set; }
        public string Kind { get; set; } = "";
        public decimal TemperatureC { get; set; }
        public decimal HumidityPct { get; set; }
        public DateTimeOffset AppliesAt { get; set; }
        public DateTimeOffset FetchedAt { get; set; }
    }

    private sealed class AckRow
    {
        public string By { get; set; } = "";
        public DateTimeOffset At { get; set; }
        public string? Note { get; set; }
    }

    private sealed class EventRow
    {
        public long Id { get; set; }
        public string EventType { get; set; } = "";
        public DateTimeOffset OccurredAt { get; set; }
        public string? Actor { get; set; }
        public string? PayloadJson { get; set; }
    }
}