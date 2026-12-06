using Emissions.Application.Common;

namespace Emissions.Application.Assessments;

/// <summary>Read-only access to the results of es.usp_RunInference.</summary>
public interface IAssessmentQueries
{
    /// <summary>Conclusions ordered by final priority (highest first), then by release.</summary>
    Task<PagedResult<AssessmentListItemDto>> SearchAsync(AssessmentSearchQuery query, CancellationToken cancellationToken);

    /// <summary>Number of cases per priority level (all five levels, zeros included).</summary>
    Task<AssessmentSummaryDto> GetSummaryAsync(AssessmentSummaryQuery query, CancellationToken cancellationToken);

    /// <summary>Full conclusion for facility x pollutant x year; null when there is no such case.</summary>
    Task<AssessmentDetailsDto?> GetAsync(int facilityId, string pollutantCode, int year, CancellationToken cancellationToken);
}
