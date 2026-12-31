using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;

namespace ColdWatch.Application.Alerts.Services;

public class AlertLifecycleService : IAlertLifecycleService
{
    private readonly IAlertRepository _alertRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IAlertEventRepository? _eventRepository;
    private readonly IAlertRuleRepository? _ruleRepository;
    private readonly IWeatherReadingRepository? _weatherReadingRepository;
    private readonly IRoomRequirementRepository? _roomRequirementRepository;

    public AlertLifecycleService(
        IAlertRepository alertRepository,
        IUnitOfWork unitOfWork,
        IClock clock,
        IAlertEventRepository? eventRepository = null,
        IAlertRuleRepository? ruleRepository = null,
        IWeatherReadingRepository? weatherReadingRepository = null,
        IRoomRequirementRepository? roomRequirementRepository = null)
    {
        _alertRepository = alertRepository;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _eventRepository = eventRepository;
        _ruleRepository = ruleRepository;
        _weatherReadingRepository = weatherReadingRepository;
        _roomRequirementRepository = roomRequirementRepository;
    }

    public async Task AcknowledgeAlertAsync(
        long alertId,
        int userId,
        string? note,
        CancellationToken ct = default)
    {
        if (userId <= 0)
            throw new DomainRuleViolationException("Invalid user ID.");

        var alert = await _alertRepository.GetByIdAsync(alertId, ct)
            ?? throw new NotFoundException($"Alert {alertId} not found.");

        if (alert.State != AlertState.Open)
            throw new DomainRuleViolationException(
                "Only open alerts can be acknowledged.");

        var now = _clock.UtcNow;

        var acknowledgement = new AlertAcknowledgement
        {
            AlertId = alertId,
            UserId = userId,
            AcknowledgedAt = now,
            Note = note
        };

        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            await _alertRepository.AddAcknowledgementAsync(
                acknowledgement, ct);

            alert.State = AlertState.Acknowledged;
            await _alertRepository.UpdateAsync(alert, ct);

            if (_eventRepository is not null)
            {
                await _eventRepository.AddAsync(new AlertEvent
                {
                    AlertId = alertId,
                    EventType = AlertEventType.Acknowledged,
                    OccurredAt = now,
                    ActorUserId = userId,
                    Payload = System.Text.Json.JsonSerializer.Serialize(
                        new { note })
                }, ct);
            }

            await _unitOfWork.CommitAsync(ct);
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }

    public async Task ResolveAlertAsync(
        long alertId,
        int userId,
        string? overrideReason,
        CancellationToken ct = default)
    {
        if (userId <= 0)
            throw new DomainRuleViolationException("Invalid user ID.");

        var alert = await _alertRepository.GetByIdAsync(alertId, ct)
            ?? throw new NotFoundException($"Alert {alertId} not found.");

        if (alert.State == AlertState.Resolved)
            throw new DomainRuleViolationException(
                "Alert is already resolved.");

        var isOverride = !string.IsNullOrWhiteSpace(overrideReason);
        if (!isOverride)
            await EnsureReadingNotStillOutOfRangeAsync(alert, ct);

        var now = _clock.UtcNow;
        var reason = isOverride ? overrideReason!.Trim() : "ManuallyResolved";

        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            alert.State = AlertState.Resolved;
            alert.ResolvedAt = now;
            alert.ResolutionReason = reason;

            await _alertRepository.UpdateAsync(alert, ct);

            if (_eventRepository is not null)
            {
                await _eventRepository.AddAsync(new AlertEvent
                {
                    AlertId = alertId,
                    EventType = AlertEventType.Resolved,
                    OccurredAt = now,
                    ActorUserId = userId,
                    Payload = System.Text.Json.JsonSerializer.Serialize(
                        new { reason })
                }, ct);
            }

            await _unitOfWork.CommitAsync(ct);
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }

    private async Task EnsureReadingNotStillOutOfRangeAsync(Alert alert, CancellationToken ct)
    {
        if (_ruleRepository is null || _weatherReadingRepository is null || alert.WeatherReadingId is null)
            return;

        var rule = await _ruleRepository.GetByIdAsync(alert.RuleId, ct);
        var reading = await _weatherReadingRepository.GetByIdAsync(alert.WeatherReadingId.Value, ct);
        if (rule is null || reading is null)
            return;

        var requirements = _roomRequirementRepository is null
            ? []
            : await _roomRequirementRepository.GetCurrentByLocationAsync(reading.LocationId, ct);

        var req = requirements.FirstOrDefault(r => r.RoomId == alert.RoomId);
        if (req is null)
            return;

        var latest = (await _weatherReadingRepository.GetByLocationSinceAsync(
                reading.LocationId,
                _clock.UtcNow.AddHours(-24),
                ct))
            .Where(r => r.Kind == WeatherReadingKind.Observation)
            .OrderByDescending(r => r.AppliesAt)
            .ThenByDescending(r => r.FetchedAt)
            .FirstOrDefault();

        if (latest is null)
            return;

        if (AlertResolveRules.IsStillOutOfRange(
                rule.Condition.ToString(),
                rule.ThresholdMargin,
                req.AmbientMinC,
                req.AmbientMaxC,
                latest.TemperatureC,
                req.MinHumidity,
                req.MaxHumidity,
                latest.Humidity))
        {
            throw new DomainRuleViolationException(
                "The latest reading is still out of range. A Regional Manager can resolve it with an override reason.");
        }
    }
}
