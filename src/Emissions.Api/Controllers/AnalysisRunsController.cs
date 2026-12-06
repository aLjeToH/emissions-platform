using Emissions.Api.Authentication;
using Emissions.Application.Analysis;
using Emissions.Application.Auth;
using Emissions.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Emissions.Api.Controllers;

/// <summary>Runs of the expert system (es.usp_RunInference) in the background. Analyst and Admin only.</summary>
[ApiController]
[Route("api/v1/analysis-runs")]
[Produces("application/json")]
[Authorize(Roles = Roles.AnalystOrAdmin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class AnalysisRunsController(IAnalysisRunService service) : ControllerBase
{
    /// <summary>
    /// Queues a run for one year. Answers 202 at once with the run and a Location header;
    /// poll GET /analysis-runs/{id} for the status. 409 if a run for the year is already queued or running.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<AnalysisRunDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Start(StartAnalysisRequest request, CancellationToken cancellationToken)
    {
        var year = request.Year!.Value; // checked by StartAnalysisRequestValidator
        var result = await service.QueueAsync(year, User.GetRequiredUserId(), cancellationToken);

        switch (result.Outcome)
        {
            case QueueAnalysisOutcome.Queued:
                return AcceptedAtAction(nameof(GetById), new { id = result.Run!.Id }, result.Run);

            case QueueAnalysisOutcome.AlreadyActive:
                var conflict = ProblemDetailsFactory.CreateProblemDetails(
                    HttpContext,
                    StatusCodes.Status409Conflict,
                    $"An analysis run for {year} is already queued or running.");
                if (result.Run is not null)
                {
                    conflict.Extensions["runId"] = result.Run.Id;
                    conflict.Extensions["status"] = result.Run.Status;
                }

                return Conflict(conflict);

            default:
                var problem = ProblemDetailsFactory.CreateValidationProblemDetails(HttpContext, ModelState, StatusCodes.Status400BadRequest);
                problem.Errors[nameof(request.Year)] = [$"There is no emission data for {year}."];
                return BadRequest(problem);
        }
    }

    /// <summary>Run history, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AnalysisRunDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<AnalysisRunDto>> List(
        [FromQuery] AnalysisRunListQuery query,
        CancellationToken cancellationToken) =>
        await service.ListAsync(query, cancellationToken);

    /// <summary>Status of one run.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<AnalysisRunDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AnalysisRunDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var run = await service.GetAsync(id, cancellationToken);
        return run is null ? NotFound() : run;
    }
}
