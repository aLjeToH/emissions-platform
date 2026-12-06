using Emissions.Application.Common.Validation;
using FluentValidation;

namespace Emissions.Application.Assessments;

/// <summary>Filters for the list of conclusions. Year or facility is required: one year has ~25-40k cases.</summary>
public sealed class AssessmentSearchQuery
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    /// <summary>Required unless <see cref="FacilityId"/> is set (one facility has only a few cases per year).</summary>
    public int? Year { get; init; }

    public int? FacilityId { get; init; }

    /// <summary>Final priority rank 0..4 (0 = not enough data, 4 = critical).</summary>
    public int? Priority { get; init; }

    public string? Country { get; init; }

    public string? Sector { get; init; }

    public string? Pollutant { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = DefaultPageSize;
}

public sealed class AssessmentSummaryQuery
{
    public int? Year { get; init; }

    public string? Country { get; init; }
}

public sealed class AssessmentSearchQueryValidator : AbstractValidator<AssessmentSearchQuery>
{
    public AssessmentSearchQueryValidator()
    {
        RuleFor(q => q.Year).NotNull().When(q => q.FacilityId is null).WithMessage("Year is required unless facilityId is set.");
        RuleFor(q => q.Year).Year().When(q => q.Year is not null);
        RuleFor(q => q.FacilityId).GreaterThan(0);
        RuleFor(q => q.Priority).InclusiveBetween(0, 4);
        RuleFor(q => q.Country).CountryCode().When(q => q.Country is not null);
        RuleFor(q => q.Sector).SectorCode().When(q => q.Sector is not null);
        RuleFor(q => q.Pollutant).PollutantCode().When(q => q.Pollutant is not null);
        RuleFor(q => q.Page).PageNumber();
        RuleFor(q => q.PageSize).PageSize(AssessmentSearchQuery.MaxPageSize);
    }
}

public sealed class AssessmentSummaryQueryValidator : AbstractValidator<AssessmentSummaryQuery>
{
    public AssessmentSummaryQueryValidator()
    {
        RuleFor(q => q.Year).NotNull().Year();
        RuleFor(q => q.Country).CountryCode().When(q => q.Country is not null);
    }
}
