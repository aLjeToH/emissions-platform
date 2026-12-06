using Emissions.Api.Authentication;
using Emissions.Application.Auth;
using Emissions.Application.Common;
using Emissions.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Emissions.Api.Controllers;

/// <summary>Users and their roles. Admin only.</summary>
[ApiController]
[Route("api/v1/users")]
[Produces("application/json")]
[Authorize(Roles = Roles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class UsersController(IUserAdminService users) : ControllerBase
{
    /// <summary>Users ordered by e-mail, with roles and lockout state.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<UserDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<UserDto>> List([FromQuery] UserListQuery query, CancellationToken cancellationToken) =>
        await users.ListAsync(query, cancellationToken);

    /// <summary>
    /// Replaces the user's roles (e.g. ["Analyst","Admin"]). Takes effect at the user's next token refresh (≤ 15 min).
    /// 422 when an admin would remove their own Admin role or the last Admin.
    /// </summary>
    [HttpPut("{id}/roles")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SetRoles(string id, SetUserRolesRequest request, CancellationToken cancellationToken)
    {
        var result = await users.SetRolesAsync(id, request.Roles!, User.GetRequiredUserId(), cancellationToken);

        return result.Outcome switch
        {
            SetRolesOutcome.Updated => Ok(result.User),
            SetRolesOutcome.NotFound => NotFound(),
            SetRolesOutcome.CannotRemoveOwnAdmin => Unprocessable("You cannot remove the Admin role from your own account."),
            _ => Unprocessable("The Admin role cannot be removed from the last administrator."),
        };
    }

    private UnprocessableEntityObjectResult Unprocessable(string title) =>
        UnprocessableEntity(ProblemDetailsFactory.CreateProblemDetails(HttpContext, StatusCodes.Status422UnprocessableEntity, title));
}
