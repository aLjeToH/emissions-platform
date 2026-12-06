using System.Security.Claims;
using Emissions.Infrastructure.Authentication;

namespace Emissions.Api.Authentication;

internal static class ClaimsPrincipalExtensions
{
    /// <summary>The user id ("sub" claim) of an authenticated request.</summary>
    public static string GetRequiredUserId(this ClaimsPrincipal user) =>
        user.FindFirst(JwtOptions.UserIdClaimType)?.Value
        ?? throw new InvalidOperationException("Authenticated user has no 'sub' claim.");

    /// <summary>The e-mail ("email" claim) of an authenticated request; empty when the token has none.</summary>
    public static string GetEmail(this ClaimsPrincipal user) =>
        user.FindFirst(JwtOptions.NameClaimType)?.Value ?? string.Empty;
}
