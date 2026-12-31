using System.Text.Json;
using ColdWatch.Domain.Enums;

namespace ColdWatch.Application.Alerts.Dtos;

/// <summary>Query-string filters for GET /api/v1/alerts. Every filter is optional.</summary>
public sealed class AlertQuery
{
    public int? LocationId { get; set; }
    public int? RoomId { get; set; }
    public AlertSeverity? Severity { get; set; }
    public AlertState? Status { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public DateTimeOffset? UpdatedSince { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

/// <summary>Who is asking: Admin sees all, everyone else only the listed locations.</summary>
public sealed record AlertAccessScope(bool IsAdmin, IReadOnlyCollection<int> LocationIds)
{
    public bool CanSee(int locationId) => IsAdmin || LocationIds.Contains(locationId);
}

public class AlertListItemDto
{
    public long Id { get; set; }
    public int RoomId { get; set; }
    public string RoomName { get; set; } = "";
    public int LocationId { get; set; }
    public string LocationName { get; set; } = "";
    public string RuleCode { get; set; } = "";
    public string Message { get; set; } = "";
    public AlertSeverity Severity { get; set; }
    public AlertState State { get; set; }
    public string SourceType { get; set; } = "";
    public DateTimeOffset RaisedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public int RepeatCount { get; set; }
    public bool IsOverdue { get; set; }
}

public sealed record TriggeringReadingDto(
    long Id,
    string Kind,
    decimal TemperatureC,
    decimal HumidityPct,
    DateTimeOffset AppliesAt,
    DateTimeOffset FetchedAt);

public sealed record AcknowledgementDto(string By, DateTimeOffset At, string? Note);

public sealed record ResolutionDto(DateTimeOffset At, string? Reason);

public sealed record AlertEventDto(
    long Id,
    string EventType,
    DateTimeOffset OccurredAt,
    string? Actor,
    JsonElement Payload);

/// <summary>Same fields as a list row (flat, so the frontend can reuse them) plus the audit trail.</summary>
public sealed class AlertDetailDto : AlertListItemDto
{
    public int? RuleVersion { get; set; }
    public decimal? ThresholdSnapshot { get; set; }
    public int? RoomRequirementId { get; set; }
    public JsonElement RuleSnapshot { get; set; }
    public JsonElement StockSnapshot { get; set; }
    public TriggeringReadingDto? TriggeringReading { get; set; }
    public AcknowledgementDto? Acknowledgement { get; set; }
    public ResolutionDto? Resolution { get; set; }
    public IReadOnlyList<AlertEventDto> Events { get; set; } = [];
}

public sealed record AcknowledgeAlertRequest(string? Note);

public sealed record ResolveAlertRequest(string? OverrideReason);