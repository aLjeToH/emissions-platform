using Emissions.Application.Common;

namespace Emissions.Application.Rules;

public enum RuleChangeOutcome
{
    Changed,
    NotFound,

    /// <summary>NORMATIVE and DATA_MINING rules cannot be edited, only activated or deactivated.</summary>
    NotEditable,

    /// <summary>RowVersion does not match: someone changed the rule after the client read it.</summary>
    Conflict,

    /// <summary>The change breaks a rule of the knowledge base (unknown fact, wrong conclusion for the rule type).</summary>
    Invalid,
}

/// <param name="Rule">The rule after the change (Changed) or its current state (Conflict).</param>
/// <param name="Errors">Field → messages for Invalid.</param>
public sealed record RuleChangeResult(
    RuleChangeOutcome Outcome,
    RuleDetailsDto? Rule,
    IReadOnlyDictionary<string, string[]>? Errors = null);

/// <summary>The user who makes a change, written to the audit log.</summary>
public sealed record ChangeAuthor(string UserId, string Email);

/// <summary>Knowledge-base management (Admin). Changes take effect at the next analysis run.</summary>
public interface IRuleService
{
    Task<PagedResult<RuleListItemDto>> ListAsync(RuleListQuery query, CancellationToken cancellationToken);

    Task<RuleDetailsDto?> GetAsync(int id, CancellationToken cancellationToken);

    Task<RuleChangeResult> UpdateAsync(int id, UpdateRuleRequest request, ChangeAuthor author, CancellationToken cancellationToken);

    Task<RuleChangeResult> SetStatusAsync(int id, SetRuleStatusRequest request, ChangeAuthor author, CancellationToken cancellationToken);

    Task<PagedResult<RuleAuditDto>> GetAuditAsync(RuleAuditQuery query, CancellationToken cancellationToken);
}
