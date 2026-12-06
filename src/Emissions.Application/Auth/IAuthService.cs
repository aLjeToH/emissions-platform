namespace Emissions.Application.Auth;

/// <summary>Registration, login and token management.</summary>
public interface IAuthService
{
    /// <summary>Creates a user with the Analyst role.</summary>
    Task<AuthResult<CurrentUserDto>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<AuthResult<TokenResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>Exchanges a refresh token for a new token pair; the old refresh token stops working.</summary>
    Task<AuthResult<TokenResponse>> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken);

    /// <summary>Revokes the refresh token if it belongs to the user. Unknown tokens are ignored.</summary>
    Task LogoutAsync(string userId, LogoutRequest request, CancellationToken cancellationToken);

    /// <summary>Returns null when the user no longer exists.</summary>
    Task<CurrentUserDto?> GetCurrentUserAsync(string userId, CancellationToken cancellationToken);
}
