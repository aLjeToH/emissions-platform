namespace Emissions.Domain.Rules;

/// <summary>What happened to a rule.</summary>
public enum RuleAuditAction
{
    Updated,
    Activated,
    Deactivated,
}

/// <summary>
/// One change of a knowledge-base rule (es.[Rule]): who, when, old and new values as JSON.
/// RuleCode is stored next to RuleId because rerunning the thesis scripts (ES_02, DM_03, DM_07)
/// recreates rules with new Rule_IDs, while the code stays the same.
/// </summary>
public sealed class RuleAuditEntry
{
    // For EF Core materialization.
    private RuleAuditEntry()
    {
        RuleCode = string.Empty;
        ChangedBy = string.Empty;
        ChangedByEmail = string.Empty;
        OldValueJson = string.Empty;
        NewValueJson = string.Empty;
    }

    public RuleAuditEntry(
        int ruleId,
        string ruleCode,
        RuleAuditAction action,
        string changedBy,
        string changedByEmail,
        DateTimeOffset changedAt,
        string oldValueJson,
        string newValueJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(changedBy);

        RuleId = ruleId;
        RuleCode = ruleCode;
        Action = action;
        ChangedBy = changedBy;
        ChangedByEmail = changedByEmail;
        ChangedAt = changedAt;
        OldValueJson = oldValueJson;
        NewValueJson = newValueJson;
    }

    public long Id { get; private set; }

    /// <summary>es.[Rule].Rule_ID at the time of the change.</summary>
    public int RuleId { get; private set; }

    public string RuleCode { get; private set; }

    public RuleAuditAction Action { get; private set; }

    /// <summary>User id; the e-mail is kept too, so the log stays readable if the user is deleted.</summary>
    public string ChangedBy { get; private set; }

    public string ChangedByEmail { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public string OldValueJson { get; private set; }

    public string NewValueJson { get; private set; }
}
