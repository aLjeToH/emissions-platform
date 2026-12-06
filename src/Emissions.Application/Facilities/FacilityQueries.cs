using System.ComponentModel.DataAnnotations;

namespace Emissions.Application.Facilities;

/// <summary>
/// Facility search parameters (bound from the query string).
/// Validation attributes give a 400 ProblemDetails response for bad input.
/// </summary>
public sealed class FacilitySearchQuery
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    /// <summary>Part of the facility name or INSPIRE id.</summary>
    [StringLength(100)]
    public string? Search { get; init; }

    /// <summary>ISO country code, e.g. DE.</summary>
    [StringLength(10)]
    public string? Country { get; init; }

    /// <summary>E-PRTR sector code 1..9.</summary>
    [StringLength(10)]
    public string? Sector { get; init; }

    /// <summary>Pollutant code, e.g. CO2: only facilities that reported it.</summary>
    [StringLength(50)]
    public string? Pollutant { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = DefaultPageSize;

    /// <summary>name, country or id; a leading minus sorts descending (e.g. -name).</summary>
    [RegularExpression("^-?(name|country|id)$", ErrorMessage = "Sort must be one of: name, country, id (prefix with - for descending).")]
    public string Sort { get; init; } = "name";
}

/// <summary>Filters for the yearly emissions of one facility.</summary>
public sealed class FacilityEmissionsQuery : IValidatableObject
{
    /// <summary>Pollutant code; all pollutants when empty.</summary>
    [StringLength(50)]
    public string? Pollutant { get; init; }

    /// <summary>First year (inclusive).</summary>
    [Range(1900, 2100)]
    public int? From { get; init; }

    /// <summary>Last year (inclusive).</summary>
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
