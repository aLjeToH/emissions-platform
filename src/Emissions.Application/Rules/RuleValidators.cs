using System.Globalization;
using FluentValidation;

namespace Emissions.Application.Rules;

/// <summary>Operators supported by the inference procedure (CK_Cond_Op on es.Rule_Condition).</summary>
public static class RuleOperators
{
    public const string In = "IN";

    public static IReadOnlyList<string> All { get; } = ["=", "<>", In, ">", ">=", "<", "<="];

    public static IReadOnlyList<string> Numeric { get; } = [">", ">=", "<", "<="];

    public static bool IsLowerBound(string op) => op is ">" or ">=";

    public static bool IsUpperBound(string op) => op is "<" or "<=";

    /// <summary>The procedure compares with TRY_CAST(Value AS FLOAT): invariant culture, dot as decimal separator.</summary>
    public static bool TryParseNumber(string value, out double number) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
}

public sealed class RuleConditionInputValidator : AbstractValidator<RuleConditionInput>
{
    public RuleConditionInputValidator()
    {
        RuleFor(c => c.FactCode).NotEmpty().MaximumLength(50);
        RuleFor(c => c.Operator)
            .Must(op => RuleOperators.All.Contains(op))
            .WithMessage("Operator must be one of: =, <>, IN, >, >=, <, <=.");
        RuleFor(c => c.Value).NotEmpty().MaximumLength(400);

        // A non-numeric threshold would silently never match: TRY_CAST(... AS FLOAT) returns NULL.
        RuleFor(c => c.Value)
            .Must(v => RuleOperators.TryParseNumber(v, out _))
            .When(c => RuleOperators.Numeric.Contains(c.Operator) && !string.IsNullOrEmpty(c.Value))
            .WithMessage("For >, >=, < and <= the value must be a number with a dot as decimal separator, e.g. 0.3333.");

        RuleFor(c => c.Value)
            .Must(v => v.Split(',').All(part => part.Trim().Length > 0))
            .When(c => c.Operator == RuleOperators.In && !string.IsNullOrEmpty(c.Value))
            .WithMessage("For IN the value is a comma-separated list without empty items, e.g. CO2,NOX.");
    }
}

public sealed class UpdateRuleRequestValidator : AbstractValidator<UpdateRuleRequest>
{
    public const int MaxConditions = 20;

    public UpdateRuleRequestValidator()
    {
        RuleFor(r => r.DescriptionUa).NotEmpty().MaximumLength(500);
        RuleFor(r => r.RecommendationUa).NotEmpty().MaximumLength(1000);
        RuleFor(r => r.ExplanationUa).NotEmpty().MaximumLength(1000);
        RuleFor(r => r.PriorityRank).InclusiveBetween(0, 4);
        RuleFor(r => r.PriorityShift).InclusiveBetween(-4, 4);
        RuleFor(r => r.Confidence).InclusiveBetween(0m, 1m);
        RuleFor(r => r.RowVersion).NotEmpty().Must(RowVersionFormat.IsValid).WithMessage(RowVersionFormat.Message);

        RuleFor(r => r.Conditions)
            .NotEmpty().WithMessage("A rule needs at least one condition.")
            .Must(c => c.Count <= MaxConditions).WithMessage($"A rule can have at most {MaxConditions} conditions.");
        RuleForEach(r => r.Conditions).SetValidator(new RuleConditionInputValidator());

        // "The lower threshold must be less than the upper one" (ТЗ): e.g. TREND_INDEX > 3 AND TREND_INDEX < 2 never matches.
        RuleFor(r => r.Conditions)
            .Must(HaveConsistentRanges)
            .When(r => r.Conditions is { Count: > 0 })
            .WithMessage("For the same fact the lower threshold (>, >=) must be less than the upper threshold (<, <=).");
    }

    private static bool HaveConsistentRanges(IReadOnlyList<RuleConditionInput> conditions)
    {
        foreach (var group in conditions.GroupBy(c => c.FactCode, StringComparer.OrdinalIgnoreCase))
        {
            var lower = Bounds(group, RuleOperators.IsLowerBound);
            var upper = Bounds(group, RuleOperators.IsUpperBound);
            if (lower.Count > 0 && upper.Count > 0 && lower.Max() >= upper.Min())
            {
                return false;
            }
        }

        return true;
    }

    private static List<double> Bounds(IEnumerable<RuleConditionInput> conditions, Func<string, bool> isBound) =>
        conditions
            .Where(c => isBound(c.Operator))
            .Select(c => RuleOperators.TryParseNumber(c.Value, out var n) ? (double?)n : null)
            .OfType<double>()
            .ToList();
}

public sealed class SetRuleStatusRequestValidator : AbstractValidator<SetRuleStatusRequest>
{
    public SetRuleStatusRequestValidator()
    {
        RuleFor(r => r.IsActive).NotNull();
        RuleFor(r => r.RowVersion).NotEmpty().Must(RowVersionFormat.IsValid).WithMessage(RowVersionFormat.Message);
    }
}

/// <summary>SQL Server rowversion is 8 bytes; the API sends it as base64.</summary>
public static class RowVersionFormat
{
    public const string Message = "RowVersion must be the base64 value returned by GET /rules/{id}.";

    public static bool IsValid(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        var buffer = new byte[8];
        return Convert.TryFromBase64String(value, buffer, out var written) && written == 8;
    }
}
