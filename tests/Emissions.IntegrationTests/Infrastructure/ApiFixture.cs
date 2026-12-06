using System.Net.Http.Headers;
using System.Net.Http.Json;
using DotNet.Testcontainers.Builders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Emissions.IntegrationTests.Infrastructure;

/// <summary>
/// One SQL Server container per test run, filled by the same db/seed/init-db.sh as docker compose,
/// and one in-memory API host pointing at it. Shared by all test classes (collection fixture).
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string DemoPassword = "Demo-Tests-2026!x";
    private const string ApiDbPassword = "Api-Tests-2026!x";

    private readonly MsSqlContainer _sql;
    private WebApplicationFactory<Program>? _factory;

    public ApiFixture()
    {
        var root = RepositoryRoot();
        _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
            .WithResourceMapping(DirectoryPath.Of(Path.Combine(root, "docs", "thesis-sql")), DirectoryPath.Of("/seed/docs/thesis-sql/"))
            .WithResourceMapping(DirectoryPath.Of(Path.Combine(root, "db")), DirectoryPath.Of("/seed/db/"))
            .Build();
    }

    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();

        var init = await _sql.ExecAsync(
            ["bash", "-c", $"SQL_HOST=localhost API_DB_PASSWORD='{ApiDbPassword}' bash /seed/db/seed/init-db.sh"]);
        if (init.ExitCode != 0)
        {
            throw new InvalidOperationException($"Seed failed:\n{init.Stdout}\n{init.Stderr}");
        }

        // The API uses its own login, as in docker compose.
        var connection = new SqlConnectionStringBuilder(_sql.GetConnectionString())
        {
            InitialCatalog = "EEA_Industrial_DW_1f",
            UserID = "emissions_api",
            Password = ApiDbPassword,
            TrustServerCertificate = true,
        }.ConnectionString;
        _apiConnection = connection;

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:EmissionsDw", connection);
            builder.UseSetting("Jwt:Issuer", "emissions-tests");
            builder.UseSetting("Jwt:Audience", "emissions-tests");
            builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdef");
            builder.UseSetting("DemoUsers:Enabled", "true");
            builder.UseSetting("DemoUsers:Password", DemoPassword);
            builder.UseSetting("HttpsRedirection:Enabled", "false");
            // Tests send many requests from one address: limits far above normal.
            builder.UseSetting("RateLimiting:AnonymousPerMinute", "100000");
            builder.UseSetting("RateLimiting:AuthenticatedPerMinute", "100000");
            builder.UseSetting("RateLimiting:AuthPerMinute", "10000");
        });

        Client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _sql.DisposeAsync();
    }

    /// <summary>A new client with its own cookie container (like a separate browser).</summary>
    public HttpClient CreateClient() => _factory!.CreateClient();

    private string _apiConnection = string.Empty;

    /// <summary>Runs a statement against the test database (to set up states the API cannot create, e.g. old tokens).</summary>
    public async Task ExecuteSqlAsync(string sql, params SqlParameter[] parameters)
    {
        await using var connection = new SqlConnection(_apiConnection);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>A client that sends the access token of the given user.</summary>
    public async Task<HttpClient> ClientForAsync(string email, string password = DemoPassword)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<TokenResponse>();

        var client = _factory!.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Emissions.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root (Emissions.slnx) not found.");
    }

    private sealed record TokenResponse(string AccessToken, string RefreshToken);
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
