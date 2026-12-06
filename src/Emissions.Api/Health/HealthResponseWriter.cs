using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Emissions.Api.Health;

/// <summary>
/// JSON body for GET /health: overall status and each check with its duration.
/// Exception details are not included: the endpoint is public.
/// </summary>
internal static class HealthResponseWriter
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        var body = new
        {
            status = report.Status.ToString(),
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                durationMs = Math.Round(e.Value.Duration.TotalMilliseconds),
            }),
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(body, Json));
    }
}
