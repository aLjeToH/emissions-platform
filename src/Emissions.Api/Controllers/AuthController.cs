using Emissions.Api.Authentication;
using Emissions.Api.RateLimiting;
using Emissions.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Emissions.Api.Controllers;

/// <summary>Registration, login and tokens.</summary>
[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    /// <summary>Registers a new user with the Analyst role.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthPolicy)]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.RegisterAsync(request, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(Me), null, result.Value)
            : ToProblem(result);
    }

    /// <summary>
    /// Returns an access token (15 min) and a refresh token (7 days).
    /// After 5 wrong passwords the account is locked for 15 minutes; the response is the same 401.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthPolicy)]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Exchanges a refresh token for a new pair. Each refresh token works only once.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthPolicy)]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.RefreshAsync(request, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Revokes the refresh token. The access token stays valid until it expires.</summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(LogoutRequest request, CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(CurrentUserId(), request, cancellationToken);
        return NoContent();
    }

    /// <summary>The current user and roles.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var user = await authService.GetCurrentUserAsync(CurrentUserId(), cancellationToken);
        // A valid token of a deleted user: treat as not authenticated.
        return user is null ? Unauthorized() : Ok(user);
    }

    private string CurrentUserId() => User.GetRequiredUserId();

    private ObjectResult ToProblem<T>(AuthResult<T> result)
    {
        var (status, title) = result.Error switch
        {
            AuthError.InvalidCredentials => (StatusCodes.Status401Unauthorized,
                "Invalid e-mail or password, or the account is temporarily locked after too many failed attempts."),
            AuthError.EmailTaken => (StatusCodes.Status409Conflict, "A user with this e-mail already exists."),
            AuthError.WeakPassword => (StatusCodes.Status400BadRequest, "The password does not meet the requirements."),
            AuthError.InvalidRefreshToken => (StatusCodes.Status401Unauthorized, "The refresh token is invalid or expired. Log in again."),
            _ => (StatusCodes.Status400BadRequest, "The request could not be processed."),
        };

        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, title);
        if (result.Details.Count > 0)
        {
            problem.Extensions["errors"] = result.Details;
        }

        return new ObjectResult(problem) { StatusCode = status };
    }
}
