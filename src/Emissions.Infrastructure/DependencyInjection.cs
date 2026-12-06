using Emissions.Application.Analysis;
using Emissions.Application.Assessments;
using Emissions.Infrastructure.Analysis;
using Emissions.Infrastructure.Caching;
using Emissions.Application.Auth;
using Emissions.Application.Facilities;
using Emissions.Application.References;
using Emissions.Application.Rules;
using Emissions.Application.Users;
using Emissions.Infrastructure.Rules;
using Emissions.Application.Stats;
using Emissions.Infrastructure.Persistence.Sql;
using Emissions.Infrastructure.Authentication;
using Emissions.Infrastructure.Identity;
using Emissions.Infrastructure.Persistence.App;
using Emissions.Infrastructure.Persistence.Queries;
using Emissions.Infrastructure.Persistence.Scaffolded;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Emissions.Infrastructure;

/// <summary>
/// Registers the Infrastructure layer services (data access, identity, tokens; later: Dapper, background jobs).
/// </summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "EmissionsDw";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Connection string comes from configuration (User Secrets in Development, environment variables in Docker).
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured. Set it with dotnet user-secrets " +
                $"or the ConnectionStrings__{ConnectionStringName} environment variable.");
        }

        services.AddSingleton(TimeProvider.System);

        // Thesis database (dbo, es, dm): scaffolded, read-mostly, no migrations.
        services.AddDbContext<EmissionsDwContext>(options => options
            .UseSqlServer(connectionString)
            // Most of the API only reads data: no change tracking by default.
            // Writes (rules, later) opt in explicitly with AsTracking().
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

        // Application schema [app]: code-first with migrations; the migrations history table is in [app] too.
        services.AddDbContext<AppDbContext>(options => options
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", AppDbContext.Schema)));

        // Cache: decorators around the query classes (the controllers do not know about the cache).
        services.AddMemoryCache();
        services.AddSingleton<QueryCache>();
        services.AddSingleton<YearCacheInvalidator>();

        services.AddScoped<ReferenceDataQueries>();
        services.AddScoped<IReferenceDataQueries>(sp => new CachedReferenceDataQueries(
            sp.GetRequiredService<ReferenceDataQueries>(), sp.GetRequiredService<QueryCache>()));

        services.AddScoped<IFacilityQueries, FacilityQueries>();

        services.AddScoped<AssessmentQueries>();
        services.AddScoped<IAssessmentQueries>(sp => new CachedAssessmentQueries(
            sp.GetRequiredService<AssessmentQueries>(), sp.GetRequiredService<QueryCache>(), sp.GetRequiredService<YearCacheInvalidator>()));

        // Dapper: heavy aggregations and stored procedure calls.
        services.AddSingleton(new SqlConnectionFactory(connectionString));
        services.AddScoped<StatsQueries>();
        services.AddScoped<IStatsQueries>(sp => new CachedStatsQueries(
            sp.GetRequiredService<StatsQueries>(), sp.GetRequiredService<QueryCache>(), sp.GetRequiredService<YearCacheInvalidator>()));

        // Analysis runs: in-memory queue + one background worker that calls es.usp_RunInference.
        services.AddSingleton<AnalysisQueue>();
        services.AddScoped<InferenceRunner>();
        services.AddScoped<IAnalysisRunService, AnalysisRunService>();
        services.AddHostedService<AnalysisRunWorker>();

        // Knowledge base: rules with RowVersion and audit.
        services.AddScoped<IRuleService, RuleService>();

        // GET /health: can the API reach the database through both contexts?
        services.AddHealthChecks()
            .AddDbContextCheck<EmissionsDwContext>("thesis-database")
            .AddDbContextCheck<AppDbContext>("app-schema");

        AddIdentityAndTokens(services, configuration);

        return services;
    }

    private static void AddIdentityAndTokens(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<DemoUsersOptions>()
            .Bind(configuration.GetSection(DemoUsersOptions.SectionName))
            .ValidateDataAnnotations();

        // Identity without cookies: the API authenticates with JWT bearer tokens only.
        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager();

        services.AddScoped<TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IdentitySeeder>();
        services.AddScoped<IUserAdminService, UserAdminService>();
    }
}
