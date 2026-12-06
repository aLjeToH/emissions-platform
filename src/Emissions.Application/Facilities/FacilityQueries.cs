using Emissions.Application.Common.Validation;
using FluentValidation;

namespace Emissions.Application.Facilities;

/// <summary>Facility search parameters (bound from the query string).</summary>
public sealed class FacilitySearchQuery
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static readonly IReadOnlyList<string> SortValues = ["name", "-name", "country", "-country", "id", "-id"];

    /// <summary>Part of the facility name or INSPIRE id.</summary>
    public string? Search { get; init; }

    /// <summary>ISO country code, e.g. DE.</summary>
    public string? Country { get; init; }

    /// <summary>E-PRTR sector code 1..9.</summary>
    public string? Sector { get; init; }

    /// <summary>Pollutant code, e.g. CO2: only facilities that reported it.</summary>
    public string? Pollutant { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = DefaultPageSize;

    /// <summary>name, country or id; a leading minus sorts descending (e.g. -name).</summary>
    public string Sort { get; init; } = "name";
}

public sealed class FacilitySearchQueryValidator : AbstractValidator<FacilitySearchQuery>
{
    public FacilitySearchQueryValidator()
    {
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.Country).CountryCode().When(q => q.Country is not null);
        RuleFor(q => q.Sector).SectorCode().When(q => q.Sector is not null);
        RuleFor(q => q.Pollutant).PollutantCode().When(q => q.Pollutant is not null);
        RuleFor(q => q.Page).PageNumber();
        RuleFor(q => q.PageSize).PageSize(FacilitySearchQuery.MaxPageSize);
        RuleFor(q => q.Sort)
            .Must(sort => FacilitySearchQuery.SortValues.Contains(sort))
            .WithMessage("Sort must be one of: name, country, id (prefix with - for descending).");
    }
}

/// <summary>Filters for the yearly emissions of one facility.</summary>
public sealed class FacilityEmissionsQuery
{
    /// <summary>Pollutant code; all pollutants when empty.</summary>
    public string? Pollutant { get; init; }

    /// <summary>First year (inclusive).</summary>
    public int? From { get; init; }

    /// <summary>Last year (inclusive).</summary>
    public int? To { get; init; }
}

public sealed class FacilityEmissionsQueryValidator : AbstractValidator<FacilityEmissionsQuery>
{
    public FacilityEmissionsQueryValidator()
    {
        RuleFor(q => q.Pollutant).PollutantCode().When(q => q.Pollutant is not null);
        RuleFor(q => q.From).Year();
        RuleFor(q => q.To).Year();
        RuleFor(q => q.From)
            .LessThanOrEqualTo(q => q.To).WithMessage("'from' must not be greater than 'to'.")
            .When(q => q.From is not null && q.To is not null);
    }
}
