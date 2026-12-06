namespace Emissions.Application.Auth;

// Validation rules are in AuthValidators.cs (FluentValidation).

public sealed record RegisterRequest(string Email, string Password);

/// <param name="UseRefreshCookie">Browsers: the refresh token goes into an HttpOnly cookie instead of the body.</param>
public sealed record LoginRequest(string Email, string Password, bool UseRefreshCookie = false);

/// <summary>The token may be empty when the browser sends it in the HttpOnly cookie.</summary>
public sealed record RefreshRequest(string? RefreshToken);

public sealed record LogoutRequest(string? RefreshToken);

/// <summary>Access token (short-lived JWT) and refresh token (long-lived, single use).</summary>
public sealed record TokenResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string? RefreshToken, // null when it was set as an HttpOnly cookie
    DateTimeOffset RefreshTokenExpiresAt,
    string TokenType = "Bearer");

public sealed record CurrentUserDto(string Id, string Email, IReadOnlyList<string> Roles);
