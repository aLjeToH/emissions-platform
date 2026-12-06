namespace Emissions.Application.Auth;

// Validation rules are in AuthValidators.cs (FluentValidation).

public sealed record RegisterRequest(string Email, string Password);

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken);

/// <summary>Access token (short-lived JWT) and refresh token (long-lived, single use).</summary>
public sealed record TokenResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    string TokenType = "Bearer");

public sealed record CurrentUserDto(string Id, string Email, IReadOnlyList<string> Roles);
