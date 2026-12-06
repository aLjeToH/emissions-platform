using System.Globalization;
using System.Reflection;
using Emissions.Api.ErrorHandling;
using Emissions.Infrastructure;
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

    // Connection string comes from configuration (User Secrets in Development, environment variables in Docker).
    var connectionString = builder.Configuration.GetConnectionString("EmissionsDw")
        ?? throw new InvalidOperationException(
            "Connection string 'EmissionsDw' is not configured. Set it with dotnet user-secrets or the ConnectionStrings__EmissionsDw environment variable.");

    builder.Services.AddInfrastructure(connectionString);

    builder.Services.AddControllers();

    // Errors: RFC 7807 ProblemDetails for exceptions and for empty error status codes (404, 405...).
    builder.Services.AddProblemDetails(options =>
        options.CustomizeProblemDetails = context =>
            context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new() { Title = "EU Emissions Platform API", Version = "v1" });

        var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
        options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, xmlFile));
    });

    var app = builder.Build();

    app.UseExceptionHandler();
    app.UseStatusCodePages();

    // One structured log line per request: method, path, status code, elapsed time.
    app.UseSerilogRequestLogging();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();

    app.UseAuthorization();

    app.MapControllers();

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
