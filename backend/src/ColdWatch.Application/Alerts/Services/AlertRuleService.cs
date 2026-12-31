using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;

namespace ColdWatch.Application.Alerts.Services;

public class AlertRuleService
{
    private readonly IAlertRuleRepository _repository;
    private readonly IClock _clock;

    public AlertRuleService(IAlertRuleRepository repository, IClock clock)
    {
        _repository = repository;
        _clock = clock;
    }

    public async Task CreateRuleAsync(AlertRule rule, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ValidateRule(rule);

        var now = _clock.UtcNow;
        rule.Code = rule.Code.Trim();
        rule.RuleName = rule.RuleName.Trim();
        rule.CreatedAt = now;
        rule.UpdatedAt = now;

        await _repository.CreateAsync(rule, ct);
    }

    public Task<IReadOnlyList<AlertRule>> GetActiveRulesAsync(CancellationToken ct = default) =>
        _repository.GetActiveRulesAsync(ct);

    public Task<IReadOnlyList<AlertRule>> ListRulesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        includeInactive ? _repository.GetAllAsync(ct) : _repository.GetActiveRulesAsync(ct);

    /// <summary>
    /// ADR 21: Toggling IsActive updates in place; any threshold or rule change inserts a new version row.
    /// </summary>
    public async Task<AlertRule> UpdateRuleAsync(int id, AlertRule incoming, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(incoming);
        var existing = await _repository.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Alert rule {id} was not found.");

        var now = _clock.UtcNow;

        var onlyActiveChanged =
            existing.RuleName == incoming.RuleName.Trim() &&
            existing.Condition == incoming.Condition &&
            existing.Metric == incoming.Metric &&
            existing.Operator == incoming.Operator &&
            existing.ThresholdMargin == incoming.ThresholdMargin &&
            existing.SustainedHours == incoming.SustainedHours &&
            existing.HorizonHours == incoming.HorizonHours &&
            existing.EvaluationSource == incoming.EvaluationSource &&
            existing.Severity == incoming.Severity;

        if (onlyActiveChanged)
        {
            await _repository.SetActiveAsync(id, incoming.IsActive, now, ct);
            existing.IsActive = incoming.IsActive;
            existing.UpdatedAt = now;
            return existing;
        }

        incoming.Code = existing.Code;
        incoming.Version = await _repository.GetMaxVersionByCodeAsync(existing.Code, ct) + 1;
        ValidateRule(incoming);
        incoming.RuleName = incoming.RuleName.Trim();
        incoming.CreatedAt = now;
        incoming.UpdatedAt = now;

        return await _repository.CreateNewVersionAsync(id, incoming, ct);
    }

    private static void ValidateRule(AlertRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Code))
            throw new ValidationException("Rule code is required.");
        if (string.IsNullOrWhiteSpace(rule.RuleName))
            throw new ValidationException("Rule name is required.");
        if (rule.Version < 1)
            throw new ValidationException("Rule version must be at least 1.");
        if (!Enum.IsDefined(rule.Condition))
            throw new ValidationException("Invalid rule condition.");

        if (rule.Condition == RuleCondition.StaleData)
        {
            if (rule.Metric.HasValue || rule.Operator.HasValue)
                throw new ValidationException("StaleData rules cannot define a metric or operator.");
        }
        else
        {
            if (!rule.Metric.HasValue || !Enum.IsDefined(rule.Metric.Value))
                throw new ValidationException("Invalid rule metric.");
            if (!rule.Operator.HasValue || !Enum.IsDefined(rule.Operator.Value))
                throw new ValidationException("Invalid rule operator.");
        }

        if (rule.SustainedHours <= 0)
            throw new ValidationException("Sustained hours must be greater than zero.");
        if (rule.HorizonHours <= 0)
            throw new ValidationException("Horizon hours must be greater than zero.");
        if (!Enum.IsDefined(rule.Severity))
            throw new ValidationException("Invalid alert severity.");
        if (!Enum.IsDefined(rule.EvaluationSource))
            throw new ValidationException("Invalid evaluation source.");
    }
}
