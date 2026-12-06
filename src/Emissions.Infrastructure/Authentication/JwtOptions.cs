using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Emissions.Infrastructure.Authentication;

/// <summary>
/// JWT settings, section "Jwt". The signing key is a secret: User Secrets locally,
/// an environment variable (Jwt__SigningKey) in Docker. Validated at startup.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Claim types in our tokens; token validation in the API uses the same names.</summary>
    public const string RoleClaimType = "role";
    public const string NameClaimType = "email";
    public const string UserIdClaimType = "sub";

    /// <summary>The same key signs tokens (TokenService) and validates them (JwtBearer).</summary>
    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    /// <summary>HMAC-SHA256 key; at least 32 characters (256 bits).</summary>
    [Required, MinLength(32)]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 60)]
    public int AccessTokenMinutes { get; init; } = 15;

    [Range(1, 30)]
    public int RefreshTokenDays { get; init; } = 7;
}
