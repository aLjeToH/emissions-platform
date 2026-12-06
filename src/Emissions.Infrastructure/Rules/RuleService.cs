using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Emissions.Application.Common;
using Emissions.Application.Rules;
using Emissions.Domain.Rules;
using Emissions.Infrastructure.Persistence.App;
using Emissions.Infrastructure.Persistence.Scaffolded;
using Emissions.Infrastructure.Persistence.Scaffolded.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Emissions.Infrastructure.Rules;

/// <summary>
/// Knowledge-base management. Writes go to es.[Rule] / es.Rule_Condition (thesis context)
/// and app.RuleAudit (application context) in ONE transaction on ONE connection.
/// </summary>
internal sealed partial class RuleService(
    EmissionsDwContext dw,
    AppDbContext app,
    TimeProvider timeProvider,
    ILogger<RuleService> logger) : IRuleService
{
    // Ukrainian texts stay readable in the audit JSON instead of З... escapes.
    private static readonly JsonSerializerOptions AuditJson = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public async Task<PagedResult<RuleListItemDto>> ListAsync(RuleListQuery query, CancellationToken cancellationToken)
    {
        var rules = dw.Rule.AsQueryable();

        if (query.Source is not null)
        {
            rules = rules.Where(r => r.KnowledgeSource == query.Source);
        }

        if (query.Type is not null)
        {
            rules = rules.Where(r => r.RuleType == query.Type);
        }

        if (query.IsActive is not null)
        {
            rules = rules.Where(r => r.IsActive == query.IsActive);
        }

        var total = await rules.CountAsync(cancellationToken);
        var items = await rules
            .OrderBy(r => r.RuleCode)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(r => new RuleListItemDto(
                r.RuleId,
                r.RuleCode,
                r.RuleType,
                r.Category,
                r.KnowledgeSource,
                r.DescriptionUa,
                r.PriorityRank,
                r.PriorityShift,
                r.Confidence,
                r.IsActive,
                r.RuleCondition.Count,
                r.KnowledgeSource == RuleEditPolicy.Expert))
            .ToListAsync(cancellationToken);

        return new PagedResult<RuleListItemDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<RuleDetailsDto?> GetAsync(int id, CancellationToken cancellationToken)
    {
        var rule = await dw.Rule.Include(r => r.RuleCondition).SingleOrDefaultAsync(r => r.RuleId == id, cancellationToken);
        return rule is null ? null : ToDetails(rule);
    }

    public async Task<RuleChangeResult> UpdateAsync(
        int id,
        UpdateRuleRequest request,
        ChangeAuthor author,
        CancellationToken cancellationToken)
    {
        var rule = await LoadForChangeAsync(id, cancellationToken);
        if (rule is null)
        {
            return new RuleChangeResult(RuleChangeOutcome.NotFound, null);
        }

        if (!RuleEditPolicy.CanEditContent(rule.KnowledgeSource))
        {
            return new RuleChangeResult(RuleChangeOutcome.NotEditable, ToDetails(rule));
        }

        var clientVersion = Convert.FromBase64String(request.RowVersion);
        if (!rule.RowVersion.AsSpan().SequenceEqual(clientVersion))
        {
            return new RuleChangeResult(RuleChangeOutcome.Conflict, ToDetails(rule));
        }

        var errors = await CheckAgainstKnowledgeBaseAsync(rule, request, cancellationToken);
        if (errors.Count > 0)
        {
            return new RuleChangeResult(RuleChangeOutcome.Invalid, null, errors);
        }

        var before = Snapshot(rule);

        rule.DescriptionUa = request.DescriptionUa.Trim();
        rule.PriorityRank = request.PriorityRank;
        rule.PriorityShift = request.PriorityShift;
        rule.RecommendationUa = request.RecommendationUa.Trim();
        rule.ExplanationUa = request.ExplanationUa.Trim();
        rule.Confidence = request.Confidence;
        ReplaceConditions(rule, request.Conditions);

        var after = Snapshot(rule);

        return await SaveWithAuditAsync(rule, clientVersion, RuleAuditAction.Updated, before, after, author, cancellationToken);
    }

    public async Task<RuleChangeResult> SetStatusAsync(
        int id,
        SetRuleStatusRequest request,
        ChangeAuthor author,
        CancellationToken cancellationToken)
    {
        var rule = await LoadForChangeAsync(id, cancellationToken);
        if (rule is null)
        {
            return new RuleChangeResult(RuleChangeOutcome.NotFound, null);
        }

        var clientVersion = Convert.FromBase64String(request.RowVersion);
        if (!rule.RowVersion.AsSpan().SequenceEqual(clientVersion))
        {
            return new RuleChangeResult(RuleChangeOutcome.Conflict, ToDetails(rule));
        }

        var isActive = request.IsActive!.Value; // checked by SetRuleStatusRequestValidator
        if (rule.IsActive == isActive)
        {
            // Nothing to change and nothing to audit.
            return new RuleChangeResult(RuleChangeOutcome.Changed, ToDetails(rule));
        }

        var before = Snapshot(rule);
        rule.IsActive = isActive;
        var after = Snapshot(rule);

        var action = isActive ? RuleAuditAction.Activated : RuleAuditAction.Deactivated;
        return await SaveWithAuditAsync(rule, clientVersion, action, before, after, author, cancellationToken);
    }

    public async Task<PagedResult<RuleAuditDto>> GetAuditAsync(RuleAuditQuery query, CancellationToken cancellationToken)
    {
        var entries = app.RuleAudit.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.RuleCode))
        {
            entries = entries.Where(a => a.RuleCode == query.RuleCode);
        }

        if (query.From is not null)
        {
            entries = entries.Where(a => a.ChangedAt >= query.From);
        }

        if (query.To is not null)
        {
            entries = entries.Where(a => a.ChangedAt <= query.To);
        }

        var total = await entries.CountAsync(cancellationToken);
        var items = await entries
            .OrderByDescending(a => a.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<RuleAuditDto>(
            items.Select(a => new RuleAuditDto(
                    a.Id, a.RuleId, a.RuleCode, a.Action.ToString(), a.ChangedBy, a.ChangedByEmail,
                    a.ChangedAt, a.OldValueJson, a.NewValueJson))
                .ToList(),
            query.Page,
            query.PageSize,
            total);
    }

    private Task<Rule?> LoadForChangeAsync(int id, CancellationToken cancellationToken) =>
        dw.Rule
            .AsTracking() // the context is NoTracking by default; changes must be tracked here
            .Include(r => r.RuleCondition)
            .SingleOrDefaultAsync(r => r.RuleId == id, cancellationToken);

    /// <summary>Checks that need the database: fact codes exist, the conclusion fits the rule type.</summary>
    private async Task<Dictionary<string, string[]>> CheckAgainstKnowledgeBaseAsync(
        Rule rule,
        UpdateRuleRequest request,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();

        var conclusionError = RuleEditPolicy.CheckConclusion(rule.RuleType, request.PriorityRank, request.PriorityShift);
        if (conclusionError is not null)
        {
            errors[rule.RuleType == RuleEditPolicy.Base ? nameof(request.PriorityRank) : nameof(request.PriorityShift)] = [conclusionError];
        }

        var knownFacts = await dw.FactDefinition.Select(f => f.FactCode).ToListAsync(cancellationToken);
        for (var i = 0; i < request.Conditions.Count; i++)
        {
            if (!knownFacts.Contains(request.Conditions[i].FactCode))
            {
                errors[$"Conditions[{i}].FactCode"] = [$"Unknown fact '{request.Conditions[i].FactCode}'. See es.Fact_Definition."];
            }
        }

        return errors;
    }

    /// <summary>
    /// Conditions are numbered 1..n. Existing rows are updated in place and extra rows removed:
    /// deleting and re-adding the same key (Rule_ID, ConditionNo) in one context is not allowed by EF.
    /// </summary>
    private static void ReplaceConditions(Rule rule, IReadOnlyList<RuleConditionInput> conditions)
    {
        var existing = rule.RuleCondition.OrderBy(c => c.ConditionNo).ToList();

        for (var i = 0; i < conditions.Count; i++)
        {
            var input = conditions[i];
            var number = i + 1;
            var row = existing.FirstOrDefault(c => c.ConditionNo == number);
            if (row is null)
            {
                rule.RuleCondition.Add(new RuleCondition
                {
                    RuleId = rule.RuleId,
                    ConditionNo = number,
                    FactCode = input.FactCode,
                    Operator = input.Operator,
                    Value = input.Value.Trim(),
                });
            }
            else
            {
                row.FactCode = input.FactCode;
                row.Operator = input.Operator;
                row.Value = input.Value.Trim();
            }
        }

        foreach (var extra in existing.Where(c => c.ConditionNo > conditions.Count))
        {
            rule.RuleCondition.Remove(extra);
        }
    }

    private async Task<RuleChangeResult> SaveWithAuditAsync(
        Rule rule,
        byte[] clientVersion,
        RuleAuditAction action,
        RuleSnapshot before,
        RuleSnapshot after,
        ChangeAuthor author,
        CancellationToken cancellationToken)
    {
        // Optimistic concurrency: the UPDATE gets "WHERE RowVersion = <what the client saw>".
        dw.Entry(rule).Property(r => r.RowVersion).OriginalValue = clientVersion;

        // Always UPDATE the rule row, even when only conditions changed: this checks the
        // RowVersion and gives the rule a new one, so the next client sees that it changed.
        dw.Entry(rule).Property(r => r.DescriptionUa).IsModified = true;

        var entry = new RuleAuditEntry(
            rule.RuleId,
            rule.RuleCode,
            action,
            author.UserId,
            author.Email,
            timeProvider.GetUtcNow(),
            JsonSerializer.Serialize(before, AuditJson),
            JsonSerializer.Serialize(after, AuditJson));

        await dw.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var transaction = await dw.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                await dw.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Someone saved the rule between our read and our write. Nothing is written (rollback on dispose).
                await transaction.RollbackAsync(cancellationToken);
                LogConflict(logger, rule.RuleCode, author.UserId);
                return new RuleChangeResult(RuleChangeOutcome.Conflict, await ReloadAsync(rule.RuleId, cancellationToken));
            }

            // The audit context joins the same connection and transaction (two DbContexts, one atomic change).
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(dw.Database.GetDbConnection())
                .Options;
            await using (var audit = new AppDbContext(options))
            {
                await audit.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);
                audit.RuleAudit.Add(entry);
                await audit.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await dw.Database.CloseConnectionAsync();
        }

        LogRuleChanged(logger, rule.RuleCode, action, author.UserId);

        // SaveChanges refreshed RowVersion from the database.
        return new RuleChangeResult(RuleChangeOutcome.Changed, ToDetails(rule));
    }

    private async Task<RuleDetailsDto?> ReloadAsync(int id, CancellationToken cancellationToken)
    {
        dw.ChangeTracker.Clear();
        return await GetAsync(id, cancellationToken);
    }

    private static RuleSnapshot Snapshot(Rule rule) => new(
        rule.DescriptionUa,
        rule.PriorityRank,
        rule.PriorityShift,
        rule.RecommendationUa,
        rule.ExplanationUa,
        rule.Confidence,
        rule.IsActive,
        rule.RuleCondition
            .OrderBy(c => c.ConditionNo)
            .Select(c => new RuleConditionDto(c.ConditionNo, c.FactCode, c.Operator, c.Value))
            .ToList());

    private static RuleDetailsDto ToDetails(Rule rule) => new(
        rule.RuleId,
        rule.RuleCode,
        rule.RuleType,
        rule.Category,
        rule.KnowledgeSource,
        rule.SourceReference,
        rule.DescriptionUa,
        rule.PriorityRank,
        rule.PriorityShift,
        rule.ForecastClass,
        rule.RecommendationUa,
        rule.ExplanationUa,
        rule.Confidence,
        rule.Support,
        rule.IsActive,
        RuleEditPolicy.CanEditContent(rule.KnowledgeSource),
        rule.CreatedAt,
        rule.RuleCondition
            .OrderBy(c => c.ConditionNo)
            .Select(c => new RuleConditionDto(c.ConditionNo, c.FactCode, c.Operator, c.Value))
            .ToList(),
        Convert.ToBase64String(rule.RowVersion));

    /// <summary>What the audit log stores before and after a change.</summary>
    private sealed record RuleSnapshot(
        string DescriptionUa,
        int? PriorityRank,
        int? PriorityShift,
        string RecommendationUa,
        string ExplanationUa,
        decimal Confidence,
        bool IsActive,
        IReadOnlyList<RuleConditionDto> Conditions);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rule {RuleCode} {Action} by {UserId}")]
    private static partial void LogRuleChanged(ILogger logger, string ruleCode, RuleAuditAction action, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rule {RuleCode}: concurrent change detected for {UserId} (409)")]
    private static partial void LogConflict(ILogger logger, string ruleCode, string userId);
}
