using System.ComponentModel.DataAnnotations;

namespace Emissions.Application.Auth;

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password);

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100)] string Password);

public sealed record RefreshRequest(
    [Required, StringLength(200)] string RefreshToken);

public sealed record LogoutRequest(
    [Required, StringLength(200)] string RefreshToken);

/// <summary>Access token (short-lived JWT) and refresh token (long-lived, single use).</summary>
public sealed record TokenResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    string TokenType = "Bearer");

public sealed record CurrentUserDto(string Id, string Email, IReadOnlyList<string> Roles);
