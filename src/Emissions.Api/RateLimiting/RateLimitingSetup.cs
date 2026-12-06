using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Threading.RateLimiting;
using Emissions.Infrastructure.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Emissions.Api.RateLimiting;

/// <summary>Limits per minute, section "RateLimiting".</summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Requests per minute from one IP address without a token.</summary>
    [Range(1, 100_000)]
    public int AnonymousPerMinute { get; init; } = 60;

    /// <summary>Requests per minute for one signed-in user.</summary>
    [Range(1, 100_000)]
    public int AuthenticatedPerMinute { get; init; } = 300;

    /// <summary>Login, registration and token refresh per minute from one IP address (password guessing).</summary>
    [Range(1, 10_000)]
    public int AuthPerMinute { get; init; } = 10;
}

internal static class RateLimitingSetup
{
    /// <summary>Stricter policy for /auth/login, /auth/register and /auth/refresh.</summary>
    public const string AuthPolicy = "auth";

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<RateLimitingOptions>>((limiter, limits) =>
            {
                var options = limits.Value;

                // Every request: per user when signed in, per IP address otherwise.
                // Needs UseAuthentication() before UseRateLimiter(), so that User is known here.
                limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                {
                    var userId = context.User.FindFirst(JwtOptions.UserIdClaimType)?.Value;
                    return userId is not null
                        ? FixedWindow("user:" + userId, options.AuthenticatedPerMinute)
                        : FixedWindow("ip:" + ClientIp(context), options.AnonymousPerMinute);
                });

                limiter.AddPolicy(AuthPolicy, context => FixedWindow("auth:" + ClientIp(context), options.AuthPerMinute));

                limiter.OnRejected = WriteRejectionAsync;
            });

        return services;
    }

    private static RateLimitPartition<string> FixedWindow(string key, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = Window,
            QueueLimit = 0, // reject at once instead of making the client wait
        });

    // Behind a reverse proxy (nginx in Docker) this is the proxy address unless forwarded headers are configured (stage 4).
    private static string ClientIp(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var http = context.HttpContext;
        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            http.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        var problems = http.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails =
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many requests.",
                Detail = "The request limit was reached. Try again after the time given in the Retry-After header.",
            },
        });
    }
}
