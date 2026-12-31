using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.Alerts.Interfaces;

public interface IAlertRuleRepository
{
    Task<IReadOnlyList<AlertRule>> GetActiveRulesAsync(
        CancellationToken ct = default);

    Task<IReadOnlyList<AlertRule>> GetAllAsync(
        CancellationToken ct = default);

    Task<AlertRule?> GetByIdAsync(
        int ruleId,
        CancellationToken ct = default);

    Task<int> GetMaxVersionByCodeAsync(
        string code,
        CancellationToken ct = default);

    Task CreateAsync(
        AlertRule rule,
        CancellationToken ct = default);

    Task SetActiveAsync(
        int ruleId,
        bool isActive,
        DateTimeOffset updatedAt,
        CancellationToken ct = default);

    Task<AlertRule> CreateNewVersionAsync(
        int oldRuleId,
        AlertRule newVersion,
        CancellationToken ct = default);
}
