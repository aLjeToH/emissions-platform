using System.Globalization;
using System.Reflection;
using Emissions.Api.Authentication;
using Emissions.Api.ErrorHandling;
using Emissions.Api.Health;
using Emissions.Api.Hosting;
using Emissions.Api.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Emissions.Api.Validation;
using Emissions.Application;
using Emissions.Infrastructure;
using Emissions.Infrastructure.Identity;
using Microsoft.OpenApi;
using Serilog;

// Bootstrap logger: catches errors that happen before the host (and its configuration) is built.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Serilog reads sinks and levels from the "Serilog" section of appsettings.
    builder.Services.AddSerilog((services, configuration) => configuration
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddJwtAuthentication();
    builder.Services.AddApiRateLimiting(builder.Configuration);
    builder.Services.AddReverseProxySupport(builder.Configuration);

    builder.Services.AddControllers(options =>
    {
        // FluentValidation is the single source of input rules: MVC must not add its own
        // implicit [Required] for non-nullable reference types (e.g. RegisterRequest.Email).
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
        options.Filters.Add<FluentValidationFilter>();
    });

    // Errors: RFC 7807 ProblemDetails for exceptions and for empty error status codes (401, 403, 404, 405...).
    builder.Services.AddProblemDetails(options =>
        options.CustomizeProblemDetails = context =>
            context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo { Title = "EU Emissions Platform API", Version = "v1" });

        var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
        options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, xmlFile));

        // "Authorize" button: paste the access token from /api/v1/auth/login.
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Access token from POST /api/v1/auth/login",
        });
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
        });
    });

    var app = builder.Build();

    // Roles and (when DemoUsers:Enabled) demo users. Skipped with a warning while migrations are pending.
    await using (var scope = app.Services.CreateAsyncScope())
    {
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(CancellationToken.None);
    }

    app.UseReverseProxySupport();

    app.UseExceptionHandler();
    app.UseStatusCodePages();

    // One structured log line per request: method, path, status code, elapsed time.
    app.UseSerilogRequestLogging();

    // Swagger: always in Development; elsewhere only when Swagger:Enabled (the Docker demo).
    if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    // The container serves plain HTTP on port 8080; HTTPS is the reverse proxy's job there.
    if (app.Configuration.GetValue("HttpsRedirection:Enabled", defaultValue: true))
    {
        app.UseHttpsRedirection();
    }

    app.UseAuthentication();
    // After authentication: the global limiter partitions by signed-in user or by IP address.
    app.UseRateLimiter();
    app.UseAuthorization();

    app.MapControllers();

    app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync })
        .AllowAnonymous()
        .DisableRateLimiting(); // monitoring must not be throttled

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    // HostAbortedException is thrown on purpose by design-time tools (dotnet ef); not an error.
    Log.Fatal(ex, "Application terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>
/// Makes the entry point visible to integration tests (WebApplicationFactory&lt;Program&gt;).
/// </summary>
public partial class Program;
