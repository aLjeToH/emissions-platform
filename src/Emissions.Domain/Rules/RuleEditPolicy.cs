namespace Emissions.Domain.Rules;

/// <summary>
/// What an administrator may change in a knowledge-base rule (decision of 2026-12-06):
/// EXPERT rules can be edited fully; NORMATIVE rules come from regulations and DATA_MINING rules
/// were learned from data, so a manual edit would make them untrue — they can only be switched on or off.
/// </summary>
public static class RuleEditPolicy
{
    public const string Normative = "NORMATIVE";
    public const string Expert = "EXPERT";
    public const string DataMining = "DATA_MINING";

    public const string Base = "BASE";
    public const string Modifier = "MODIFIER";

    public static IReadOnlyList<string> KnowledgeSources { get; } = [Normative, Expert, DataMining];

    public static IReadOnlyList<string> RuleTypes { get; } = [Base, Modifier];

    /// <summary>Conditions, priority, texts and confidence.</summary>
    public static bool CanEditContent(string knowledgeSource) =>
        string.Equals(knowledgeSource, Expert, StringComparison.Ordinal);

    /// <summary>Any rule can be activated or deactivated.</summary>
    public static bool CanChangeStatus(string knowledgeSource) => KnowledgeSources.Contains(knowledgeSource);

    /// <summary>
    /// Mirrors CHECK constraint CK_Rule_Conclusion on es.[Rule]:
    /// a BASE rule sets a priority rank, a MODIFIER rule shifts it.
    /// Returns an error message, or null when the combination is valid.
    /// </summary>
    public static string? CheckConclusion(string ruleType, int? priorityRank, int? priorityShift) => ruleType switch
    {
        Base when priorityRank is null => "A BASE rule must have a priority rank (0..4).",
        Base when priorityShift is not null => "A BASE rule sets the priority rank; leave the priority shift empty.",
        Modifier when priorityShift is null => "A MODIFIER rule must have a priority shift.",
        Modifier when priorityRank is not null => "A MODIFIER rule shifts the priority; leave the priority rank empty.",
        Base or Modifier => null,
        _ => $"Unknown rule type '{ruleType}'.",
    };
}
