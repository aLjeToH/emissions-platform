using Emissions.Application.Facilities;
using Emissions.Application.References;
using Emissions.Infrastructure.Persistence.Queries;
using Emissions.Infrastructure.Persistence.Scaffolded;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Emissions.Infrastructure;

/// <summary>
/// Registers the Infrastructure layer services (data access, later: Dapper, background jobs).
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<EmissionsDwContext>(options => options
            .UseSqlServer(connectionString)
            // Most of the API only reads data: no change tracking by default.
            // Writes (rules, later) opt in explicitly with AsTracking().
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

        services.AddScoped<IReferenceDataQueries, ReferenceDataQueries>();
        services.AddScoped<IFacilityQueries, FacilityQueries>();

        return services;
    }
}
