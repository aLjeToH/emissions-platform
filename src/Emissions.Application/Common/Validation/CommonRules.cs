using FluentValidation;

namespace Emissions.Application.Common.Validation;

/// <summary>Validation rules shared by several requests.</summary>
public static class CommonRules
{
    public const int MinYear = 1900;
    public const int MaxYear = 2100;

    /// <summary>ISO 3166-1 alpha-2 country code, e.g. DE.</summary>
    public static IRuleBuilderOptions<T, string?> CountryCode<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Matches("^[A-Za-z]{2}$").WithMessage("'{PropertyName}' must be a two-letter country code, e.g. DE.");

    /// <summary>E-PRTR Annex I sector code 1..9.</summary>
    public static IRuleBuilderOptions<T, string?> SectorCode<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Matches("^[1-9]$").WithMessage("'{PropertyName}' must be a sector code from 1 to 9.");

    /// <summary>E-PRTR pollutant code, e.g. CO2, NOX, PM2.5.</summary>
    public static IRuleBuilderOptions<T, string?> PollutantCode<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(50)
            .Matches(@"^[A-Za-z0-9.\-]+$").WithMessage("'{PropertyName}' must be a pollutant code, e.g. CO2 or PM2.5.");

    public static IRuleBuilderOptions<T, int?> Year<T>(this IRuleBuilder<T, int?> rule) =>
        rule.InclusiveBetween(MinYear, MaxYear);

    public static IRuleBuilderOptions<T, int> PageNumber<T>(this IRuleBuilder<T, int> rule) =>
        rule.GreaterThanOrEqualTo(1);

    public static IRuleBuilderOptions<T, int> PageSize<T>(this IRuleBuilder<T, int> rule, int max) =>
        rule.InclusiveBetween(1, max);
}
