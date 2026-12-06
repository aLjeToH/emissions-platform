using Emissions.Api.Authentication;
using Emissions.Application.Auth;
using Emissions.Application.Common;
using Emissions.Application.Rules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Emissions.Api.Controllers;

/// <summary>
/// Knowledge base of the expert system (es.[Rule]). Admin only.
/// EXPERT rules can be edited; NORMATIVE and DATA_MINING rules can only be activated or deactivated.
/// Every change is written to the audit log; it takes effect at the next analysis run.
/// </summary>
[ApiController]
[Route("api/v1/rules")]
[Produces("application/json")]
[Authorize(Roles = Roles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class RulesController(IRuleService rules) : ControllerBase
{
    /// <summary>Rules, ordered by code; filters by knowledge source, type and state.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<RuleListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<RuleListItemDto>> List([FromQuery] RuleListQuery query, CancellationToken cancellationToken) =>
        await rules.ListAsync(query, cancellationToken);

    /// <summary>A rule with its conditions and the RowVersion to send back with PUT or PATCH.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<RuleDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RuleDetailsDto>> Get(int id, CancellationToken cancellationToken)
    {
        var rule = await rules.GetAsync(id, cancellationToken);
        return rule is null ? NotFound() : rule;
    }

    /// <summary>
    /// Changes an EXPERT rule: conditions (thresholds), priority, texts, confidence.
    /// 409 when RowVersion is outdated (someone else changed the rule), 422 for NORMATIVE and DATA_MINING rules.
    /// </summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<RuleDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(int id, UpdateRuleRequest request, CancellationToken cancellationToken) =>
        ToResponse(await rules.UpdateAsync(id, request, CurrentAuthor(), cancellationToken));

    /// <summary>Activates or deactivates any rule. 409 when RowVersion is outdated.</summary>
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType<RuleDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetStatus(int id, SetRuleStatusRequest request, CancellationToken cancellationToken) =>
        ToResponse(await rules.SetStatusAsync(id, request, CurrentAuthor(), cancellationToken));

    /// <summary>Change log: who changed which rule, when, old and new values (JSON). Newest first.</summary>
    [HttpGet("audit")]
    [ProducesResponseType<PagedResult<RuleAuditDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<RuleAuditDto>> Audit([FromQuery] RuleAuditQuery query, CancellationToken cancellationToken) =>
        await rules.GetAuditAsync(query, cancellationToken);

    private ChangeAuthor CurrentAuthor() => new(User.GetRequiredUserId(), User.GetEmail());

    private IActionResult ToResponse(RuleChangeResult result)
    {
        switch (result.Outcome)
        {
            case RuleChangeOutcome.Changed:
                return Ok(result.Rule);

            case RuleChangeOutcome.NotFound:
                return NotFound();

            case RuleChangeOutcome.NotEditable:
                var notEditable = ProblemDetailsFactory.CreateProblemDetails(
                    HttpContext,
                    StatusCodes.Status422UnprocessableEntity,
                    "This rule cannot be edited.",
                    detail: $"{result.Rule!.KnowledgeSource} rules come from regulations or from data mining and can only be " +
                            "activated or deactivated (PATCH /rules/{id}/status). Only EXPERT rules can be edited.");
                notEditable.Extensions["knowledgeSource"] = result.Rule.KnowledgeSource;
                return UnprocessableEntity(notEditable);

            case RuleChangeOutcome.Conflict:
                var conflict = ProblemDetailsFactory.CreateProblemDetails(
                    HttpContext,
                    StatusCodes.Status409Conflict,
                    "The rule was changed by someone else.",
                    detail: "Reload the rule, review the current values and apply your change again.");
                if (result.Rule is not null)
                {
                    conflict.Extensions["currentRowVersion"] = result.Rule.RowVersion;
                }

                return Conflict(conflict);

            default:
                foreach (var (field, messages) in result.Errors ?? new Dictionary<string, string[]>())
                {
                    foreach (var message in messages)
                    {
                        ModelState.AddModelError(field, message);
                    }
                }

                return ValidationProblem(ModelState);
        }
    }
}
