using System.ComponentModel.DataAnnotations;

namespace Emissions.Application.Assessments;

/// <summary>Filters for the list of conclusions. The year is required: one year has ~25-40k cases.</summary>
public sealed class AssessmentSearchQuery
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    [Required, Range(1900, 2100)]
    public int? Year { get; init; }

    /// <summary>Final priority rank 0..4 (0 = not enough data, 4 = critical).</summary>
    [Range(0, 4)]
    public int? Priority { get; init; }

    [StringLength(10)]
    public string? Country { get; init; }

    [StringLength(10)]
    public string? Sector { get; init; }

    [StringLength(50)]
    public string? Pollutant { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = DefaultPageSize;
}

public sealed class AssessmentSummaryQuery
{
    [Required, Range(1900, 2100)]
    public int? Year { get; init; }

    [StringLength(10)]
    public string? Country { get; init; }
}
