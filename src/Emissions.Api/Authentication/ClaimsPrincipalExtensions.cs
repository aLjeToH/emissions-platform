using System.Security.Claims;
using Emissions.Infrastructure.Authentication;

namespace Emissions.Api.Authentication;

internal static class ClaimsPrincipalExtensions
{
    /// <summary>The user id ("sub" claim) of an authenticated request.</summary>
    public static string GetRequiredUserId(this ClaimsPrincipal user) =>
        user.FindFirst(JwtOptions.UserIdClaimType)?.Value
        ?? throw new InvalidOperationException("Authenticated user has no 'sub' claim.");
}
