namespace Emissions.Application.Rules;

public sealed record RuleConditionDto(int No, string FactCode, string Operator, string Value);

public sealed record RuleListItemDto(
    int Id,
    string Code,
    string Type,
    string Category,
    string KnowledgeSource,
    string DescriptionUa,
    int? PriorityRank,
    int? PriorityShift,
    decimal Confidence,
    bool IsActive,
    int ConditionCount,
    bool IsEditable);

/// <summary>
/// A rule with its conditions. RowVersion (base64) must be sent back with PUT and PATCH:
/// if someone changed the rule in between, the API answers 409 instead of overwriting their change.
/// </summary>
public sealed record RuleDetailsDto(
    int Id,
    string Code,
    string Type,
    string Category,
    string KnowledgeSource,
    string? SourceReference,
    string DescriptionUa,
    int? PriorityRank,
    int? PriorityShift,
    string? ForecastClass,
    string RecommendationUa,
    string ExplanationUa,
    decimal Confidence,
    int? Support,
    bool IsActive,
    bool IsEditable,
    DateTime CreatedAt,
    IReadOnlyList<RuleConditionDto> Conditions,
    string RowVersion);

/// <summary>Body of PUT /rules/{id} (EXPERT rules only). Code, type, category and source are not editable.</summary>
public sealed record UpdateRuleRequest(
    string DescriptionUa,
    int? PriorityRank,
    int? PriorityShift,
    string RecommendationUa,
    string ExplanationUa,
    decimal Confidence,
    IReadOnlyList<RuleConditionInput> Conditions,
    string RowVersion);

/// <summary>A condition of the rule; all conditions are joined with AND, in the given order.</summary>
public sealed record RuleConditionInput(string FactCode, string Operator, string Value);

/// <summary>Body of PATCH /rules/{id}/status.</summary>
public sealed record SetRuleStatusRequest(bool? IsActive, string RowVersion);

public sealed record RuleAuditDto(
    long Id,
    int RuleId,
    string RuleCode,
    string Action,
    string ChangedBy,
    string ChangedByEmail,
    DateTimeOffset ChangedAt,
    string OldValueJson,
    string NewValueJson);
