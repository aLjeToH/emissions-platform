using System.ComponentModel.DataAnnotations;

namespace Emissions.Application.Stats;

/// <summary>Year and pollutant: kilograms of different pollutants cannot be added up, so both are required.</summary>
public class YearPollutantQuery
{
    [Required, Range(1900, 2100)]
    public int? Year { get; init; }

    [Required, StringLength(50)]
    public string? Pollutant { get; init; }

    /// <summary>Optional ISO country code.</summary>
    [StringLength(10)]
    public string? Country { get; init; }
}

public sealed class TopEmittersQuery : YearPollutantQuery
{
    public const int MaxLimit = 100;

    [Range(1, MaxLimit)]
    public int Limit { get; init; } = 10;
}

public sealed class CountryTrendQuery : IValidatableObject
{
    [Required, StringLength(10)]
    public string? Country { get; init; }

    [Required, StringLength(50)]
    public string? Pollutant { get; init; }

    [Range(1900, 2100)]
    public int? From { get; init; }

    [Range(1900, 2100)]
    public int? To { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is not null && To is not null && From > To)
        {
            yield return new ValidationResult("'from' must not be greater than 'to'.", [nameof(From), nameof(To)]);
        }
    }
}
