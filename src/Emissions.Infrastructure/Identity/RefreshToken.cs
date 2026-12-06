namespace Emissions.Infrastructure.Identity;

/// <summary>
/// A refresh token issued to a user. Only the SHA-256 hash is stored:
/// a leaked database row cannot be used to get new access tokens.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }

    public required string UserId { get; set; }

    /// <summary>Hex SHA-256 of the token value the client holds.</summary>
    public required string TokenHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Set when the token is used (rotation), on logout, or when token reuse is detected.</summary>
    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>Rotated, Logout or ReuseDetected.</summary>
    public string? RevokedReason { get; set; }

    /// <summary>Hash of the token that replaced this one on rotation (audit trail).</summary>
    public string? ReplacedByTokenHash { get; set; }

    public AppUser? User { get; set; }
}
