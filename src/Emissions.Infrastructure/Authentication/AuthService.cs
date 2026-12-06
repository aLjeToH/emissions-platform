using Emissions.Application.Auth;
using Emissions.Infrastructure.Identity;
using Emissions.Infrastructure.Persistence.App;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Emissions.Infrastructure.Authentication;

internal sealed partial class AuthService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    AppDbContext db,
    TokenService tokenService,
    TimeProvider timeProvider,
    IOptions<JwtOptions> jwtOptions,
    ILogger<AuthService> logger) : IAuthService
{
    private readonly TimeSpan _reuseLeeway = TimeSpan.FromSeconds(jwtOptions.Value.RefreshReuseLeewaySeconds);

    private const string ReasonRotated = "Rotated";
    private const string ReasonLogout = "Logout";
    private const string ReasonReuseDetected = "ReuseDetected";

    public async Task<AuthResult<CurrentUserDto>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return AuthResult.Failure<CurrentUserDto>(AuthError.EmailTaken);
        }

        var user = new AppUser { UserName = email, Email = email, CreatedAt = timeProvider.GetUtcNow() };
        var created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            // DuplicateUserName/DuplicateEmail can still happen in a race with another registration.
            return created.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail")
                ? AuthResult.Failure<CurrentUserDto>(AuthError.EmailTaken)
                : AuthResult.Failure<CurrentUserDto>(AuthError.WeakPassword, created.Errors.Select(e => e.Description).ToList());
        }

        // Self-registration always gives the Analyst role; Admin is granted only by another admin.
        await userManager.AddToRoleAsync(user, Roles.Analyst);
        LogUserRegistered(logger, user.Id);

        return AuthResult.Success<CurrentUserDto>(new CurrentUserDto(user.Id, email, [Roles.Analyst]));
    }

    public async Task<AuthResult<TokenResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return AuthResult.Failure<TokenResponse>(AuthError.InvalidCredentials);
        }

        // lockoutOnFailure: after several wrong passwords the account is locked for a while.
        var check = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (check.IsLockedOut)
        {
            // Logged for the operators, but the client gets the same answer as for a wrong password:
            // a distinct "locked" response would reveal that the e-mail is registered.
            LogUserLockedOut(logger, user.Id);
            return AuthResult.Failure<TokenResponse>(AuthError.InvalidCredentials);
        }

        if (!check.Succeeded)
        {
            return AuthResult.Failure<TokenResponse>(AuthError.InvalidCredentials);
        }

        var tokens = await IssueTokensAsync(user, cancellationToken);
        LogUserLoggedIn(logger, user.Id);
        return AuthResult.Success<TokenResponse>(tokens);
    }

    public async Task<AuthResult<TokenResponse>> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            return AuthResult.Failure<TokenResponse>(AuthError.InvalidRefreshToken);
        }

        var hash = TokenService.HashRefreshToken(request.RefreshToken);
        var stored = await db.RefreshTokens
            .AsNoTracking()
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored?.User is null)
        {
            return AuthResult.Failure<TokenResponse>(AuthError.InvalidRefreshToken);
        }

        var now = timeProvider.GetUtcNow();

        if (stored.RevokedAt is not null)
        {
            if (IsRecentlyRotated(stored, now))
            {
                // Not theft: two tabs or a reload refreshed at the same moment, or the browser never got the
                // previous answer. Give this client its own new pair; the other replacement stays valid.
                LogRefreshTokenGraceReuse(logger, stored.UserId);
                return await IssueTokensAsync(stored.User, now);
            }

            // A token that was already used or revoked is presented again: it was probably stolen.
            // Revoke every active token of the user, so both the thief and the user must log in again.
            await RevokeAllActiveAsync(stored.UserId, now, cancellationToken);
            LogRefreshTokenReuse(logger, stored.UserId);
            return AuthResult.Failure<TokenResponse>(AuthError.InvalidRefreshToken);
        }

        if (stored.ExpiresAt <= now)
        {
            return AuthResult.Failure<TokenResponse>(AuthError.InvalidRefreshToken);
        }

        var (newValue, newExpiresAt) = tokenService.CreateRefreshToken();
        var newHash = TokenService.HashRefreshToken(newValue);

        // Rotation in one atomic UPDATE: only the request that still sees RevokedAt = NULL wins.
        // Two parallel refreshes with the same token cannot both get a new token pair.
        var rotated = await db.RefreshTokens
            .Where(t => t.Id == stored.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevokedReason, ReasonRotated)
                    .SetProperty(t => t.ReplacedByTokenHash, newHash),
                cancellationToken);

        if (rotated == 0)
        {
            // A parallel request with the same token rotated it a moment ago (between our read and update).
            return _reuseLeeway > TimeSpan.Zero
                ? await IssueTokensAsync(stored.User, now)
                : AuthResult.Failure<TokenResponse>(AuthError.InvalidRefreshToken);
        }

        return await IssueTokensAsync(stored.User, now, newValue, newExpiresAt);
    }

    private bool IsRecentlyRotated(RefreshToken token, DateTimeOffset now) =>
        token.RevokedReason == ReasonRotated && now - token.RevokedAt <= _reuseLeeway;

    /// <summary>
    /// Stores a new refresh token and creates the access token. The write ignores the request's cancellation:
    /// once the old token is replaced, stopping halfway would leave the client with no valid token.
    /// </summary>
    private async Task<AuthResult<TokenResponse>> IssueTokensAsync(
        AppUser user, DateTimeOffset now, string? value = null, DateTimeOffset? expiresAt = null)
    {
        if (value is null)
        {
            (value, var newExpiresAt) = tokenService.CreateRefreshToken();
            expiresAt = newExpiresAt;
        }

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = TokenService.HashRefreshToken(value),
            CreatedAt = now,
            ExpiresAt = expiresAt!.Value,
        });
        await db.SaveChangesAsync(CancellationToken.None);

        // Roles are read again, so a role change takes effect at the next refresh (within 15 minutes).
        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, accessExpiresAt) = tokenService.CreateAccessToken(user, roles);

        return AuthResult.Success<TokenResponse>(new TokenResponse(accessToken, accessExpiresAt, value, expiresAt.Value));
    }

    public async Task LogoutAsync(string userId, LogoutRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            return;
        }

        var hash = TokenService.HashRefreshToken(request.RefreshToken);
        await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(t => t.RevokedAt, timeProvider.GetUtcNow())
                    .SetProperty(t => t.RevokedReason, ReasonLogout),
                cancellationToken);
    }

    public async Task<CurrentUserDto?> GetCurrentUserAsync(string userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return null;
        }

        var roles = await userManager.GetRolesAsync(user);
        return new CurrentUserDto(user.Id, user.Email ?? string.Empty, roles.ToList());
    }

    private async Task<TokenResponse> IssueTokensAsync(AppUser user, CancellationToken cancellationToken)
    {
        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, accessExpiresAt) = tokenService.CreateAccessToken(user, roles);
        var (refreshValue, refreshExpiresAt) = tokenService.CreateRefreshToken();

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = TokenService.HashRefreshToken(refreshValue),
            CreatedAt = timeProvider.GetUtcNow(),
            ExpiresAt = refreshExpiresAt,
        });
        await db.SaveChangesAsync(cancellationToken);

        return new TokenResponse(accessToken, accessExpiresAt, refreshValue, refreshExpiresAt);
    }

    private Task<int> RevokeAllActiveAsync(string userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevokedReason, ReasonReuseDetected),
                cancellationToken);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} registered")]
    private static partial void LogUserRegistered(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} logged in")]
    private static partial void LogUserLoggedIn(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "User {UserId} is locked out after failed logins")]
    private static partial void LogUserLockedOut(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token reuse detected for user {UserId}: all tokens revoked")]
    private static partial void LogRefreshTokenReuse(ILogger logger, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refresh token of user {UserId} reused within the leeway: new pair issued")]
    private static partial void LogRefreshTokenGraceReuse(ILogger logger, string userId);
}
