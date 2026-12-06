using Emissions.Application.Assessments;
using Emissions.Application.Auth;
using Emissions.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Emissions.Api.Controllers;

/// <summary>
/// Expert-system conclusions: priority of control, forecast and explanation. Analyst and Admin only.
/// Categories are English codes; recommendation and explanation texts are Ukrainian (fields *Ua).
/// </summary>
[ApiController]
[Route("api/v1/assessments")]
[Produces("application/json")]
[Authorize(Roles = Roles.AnalystOrAdmin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class AssessmentsController(IAssessmentQueries queries) : ControllerBase
{
    /// <summary>Conclusions for a year, highest priority first; filters by priority, country, sector, pollutant.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AssessmentListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<AssessmentListItemDto>> Search(
        [FromQuery] AssessmentSearchQuery query,
        CancellationToken cancellationToken) =>
        await queries.SearchAsync(query, cancellationToken);

    /// <summary>Number of cases per priority level for a year (optionally one country).</summary>
    [HttpGet("summary")]
    [ProducesResponseType<AssessmentSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<AssessmentSummaryDto> Summary(
        [FromQuery] AssessmentSummaryQuery query,
        CancellationToken cancellationToken) =>
        await queries.GetSummaryAsync(query, cancellationToken);

    /// <summary>KPIs, levels, priority, forecast, recommendation, explanation and fired rules for one case.</summary>
    [HttpGet("{facilityId:int}/{pollutant}/{year:int}")]
    [ProducesResponseType<AssessmentDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssessmentDetailsDto>> Get(
        int facilityId,
        string pollutant,
        int year,
        CancellationToken cancellationToken)
    {
        var assessment = await queries.GetAsync(facilityId, pollutant, year, cancellationToken);
        return assessment is null ? NotFound() : assessment;
    }
}
