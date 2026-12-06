using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Emissions.Api.Hosting;

/// <summary>
/// X-Forwarded-For / X-Forwarded-Proto from a reverse proxy (nginx in front of the API).
/// Off by default: trusting these headers from anyone would let a client fake its IP address
/// and get around the rate limiter. Section "ForwardedHeaders":
///   Enabled: true
///   KnownNetworks: [ "172.16.0.0/12" ]   // CIDR of the proxy (e.g. the Docker network)
/// </summary>
internal static class ProxySetup
{
    public const string SectionName = "ForwardedHeaders";

    public static IServiceCollection AddReverseProxySupport(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        if (!section.GetValue<bool>("Enabled"))
        {
            return services;
        }

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();

            foreach (var cidr in section.GetSection("KnownNetworks").Get<string[]>() ?? [])
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
            }

            foreach (var address in section.GetSection("KnownProxies").Get<string[]>() ?? [])
            {
                options.KnownProxies.Add(IPAddress.Parse(address));
            }
        });

        return services;
    }

    public static WebApplication UseReverseProxySupport(this WebApplication app)
    {
        if (app.Configuration.GetSection(SectionName).GetValue<bool>("Enabled"))
        {
            // First in the pipeline: rate limiting and logging must see the real client address.
            app.UseForwardedHeaders();
        }

        return app;
    }
}
