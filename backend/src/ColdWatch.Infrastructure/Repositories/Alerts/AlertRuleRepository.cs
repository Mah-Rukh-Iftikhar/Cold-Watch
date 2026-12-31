using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;
using Dapper;
using Npgsql;

namespace ColdWatch.Infrastructure.Repositories.Alerts;

public sealed class AlertRuleRepository : IAlertRuleRepository
{
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly IUnitOfWork _unitOfWork;

    public AlertRuleRepository(IDbConnectionFactory connectionFactory, IUnitOfWork unitOfWork)
    {
        _connectionFactory = connectionFactory;
        _unitOfWork = unitOfWork;
    }

    private const string SelectColumns = """
        id AS "RuleId",
        code AS "Code",
        rule_name AS "RuleName",
        version AS "Version",
        condition AS "Condition",
        metric AS "Metric",
        operator AS "Operator",
        threshold_margin AS "ThresholdMargin",
        sustained_hours AS "SustainedHours",
        horizon_hours AS "HorizonHours",
        CASE evaluation_source
            WHEN 'Observation' THEN 'Actual'
            ELSE evaluation_source
        END AS "EvaluationSource",
        severity AS "Severity",
        is_active AS "IsActive",
        created_at AS "CreatedAt",
        updated_at AS "UpdatedAt"
        """;

    public async Task<IReadOnlyList<AlertRule>> GetActiveRulesAsync(CancellationToken ct = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);
        var sql = $"""
            SELECT {SelectColumns}
            FROM alert_rule
            WHERE is_active = TRUE
            ORDER BY id;
            """;

        return (await connection.QueryAsync<AlertRule>(new CommandDefinition(sql, cancellationToken: ct))).AsList();
    }

    public async Task<IReadOnlyList<AlertRule>> GetAllAsync(CancellationToken ct = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);
        var sql = $"""
            SELECT {SelectColumns}
            FROM alert_rule
            ORDER BY code, version DESC;
            """;

        return (await connection.QueryAsync<AlertRule>(new CommandDefinition(sql, cancellationToken: ct))).AsList();
    }

    public async Task<AlertRule?> GetByIdAsync(int ruleId, CancellationToken ct = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);
        var sql = $"""
            SELECT {SelectColumns}
            FROM alert_rule
            WHERE id = @RuleId;
            """;

        return await connection.QuerySingleOrDefaultAsync<AlertRule>(
            new CommandDefinition(sql, new { RuleId = ruleId }, cancellationToken: ct));
    }

    public async Task<int> GetMaxVersionByCodeAsync(string code, CancellationToken ct = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                "SELECT COALESCE(MAX(version), 0) FROM alert_rule WHERE code = @code;",
                new { code },
                cancellationToken: ct));
    }

    public async Task CreateAsync(AlertRule rule, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rule);
        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);
        try
        {
            rule.RuleId = await connection.QuerySingleAsync<int>(
                new CommandDefinition(InsertSql, MapParams(rule), cancellationToken: ct));
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException($"An active rule with code '{rule.Code}' or version {rule.Version} already exists.");
        }
    }

    public async Task SetActiveAsync(int ruleId, bool isActive, DateTimeOffset updatedAt, CancellationToken ct = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);
        try
        {
            await connection.ExecuteAsync(
                new CommandDefinition(
                    "UPDATE alert_rule SET is_active = @isActive, updated_at = @updatedAt WHERE id = @ruleId;",
                    new { ruleId, isActive, updatedAt = updatedAt.UtcDateTime },
                    cancellationToken: ct));
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("Another version of this rule code is already active.");
        }
    }

    public async Task<AlertRule> CreateNewVersionAsync(int oldRuleId, AlertRule newVersion, CancellationToken ct = default)
    {
        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            await _unitOfWork.Connection.ExecuteAsync(
                new CommandDefinition(
                    "UPDATE alert_rule SET is_active = FALSE, updated_at = @updatedAt WHERE id = @oldRuleId;",
                    new { oldRuleId, updatedAt = newVersion.UpdatedAt.UtcDateTime },
                    _unitOfWork.Transaction,
                    cancellationToken: ct));

            newVersion.RuleId = await _unitOfWork.Connection.QuerySingleAsync<int>(
                new CommandDefinition(InsertSql, MapParams(newVersion), _unitOfWork.Transaction, cancellationToken: ct));

            await _unitOfWork.CommitAsync(ct);
            return newVersion;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await _unitOfWork.RollbackAsync(ct);
            throw new ConflictException($"Could not create version {newVersion.Version} for rule '{newVersion.Code}'.");
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }

    private const string InsertSql = """
        INSERT INTO alert_rule
        (
            code, rule_name, version, condition, metric, operator,
            threshold_margin, sustained_hours, horizon_hours,
            evaluation_source, severity, is_active, created_at, updated_at
        )
        VALUES
        (
            @Code, @RuleName, @Version, @Condition, @Metric, @Operator,
            @ThresholdMargin, @SustainedHours, @HorizonHours,
            @EvaluationSource, @Severity, @IsActive, @CreatedAt, @UpdatedAt
        )
        RETURNING id;
        """;

    private static object MapParams(AlertRule rule)
    {
        var evaluationSource = rule.EvaluationSource switch
        {
            RuleEvaluationSource.Actual => "Observation",
            RuleEvaluationSource.Forecast => "Forecast",
            RuleEvaluationSource.Both => "Both",
            _ => throw new ValidationException("Invalid evaluation source.")
        };

        return new
        {
            rule.Code,
            rule.RuleName,
            rule.Version,
            Condition = rule.Condition.ToString(),
            Metric = rule.Metric?.ToString(),
            Operator = rule.Operator?.ToString(),
            rule.ThresholdMargin,
            rule.SustainedHours,
            rule.HorizonHours,
            EvaluationSource = evaluationSource,
            Severity = rule.Severity.ToString(),
            rule.IsActive,
            CreatedAt = rule.CreatedAt.UtcDateTime,
            UpdatedAt = rule.UpdatedAt.UtcDateTime
        };
    }
}
