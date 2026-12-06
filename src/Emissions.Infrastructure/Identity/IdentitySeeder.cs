using System.ComponentModel.DataAnnotations;
using Emissions.Application.Auth;
using Emissions.Infrastructure.Persistence.App;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Emissions.Infrastructure.Identity;

/// <summary>Demo users for local runs and Docker, section "DemoUsers". Off unless Enabled is true.</summary>
public sealed class DemoUsersOptions
{
    public const string SectionName = "DemoUsers";

    public bool Enabled { get; init; }

    [EmailAddress]
    public string AnalystEmail { get; init; } = "analyst@demo.local";

    [EmailAddress]
    public string AdminEmail { get; init; } = "admin@demo.local";

    /// <summary>Shared demo password (published in the README, so it is not a secret).</summary>
    public string? Password { get; init; }
}

/// <summary>
/// Creates the roles and, if enabled, the demo users. Safe to run on every start.
/// Does nothing while schema [app] has pending migrations: the API never migrates the database by itself.
/// </summary>
public sealed partial class IdentitySeeder(
    AppDbContext db,
    RoleManager<IdentityRole> roleManager,
    UserManager<AppUser> userManager,
    IOptions<DemoUsersOptions> demoUsers,
    TimeProvider timeProvider,
    ILogger<IdentitySeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        if (pending.Count > 0)
        {
            LogPendingMigrations(logger, string.Join(", ", pending));
            return;
        }

        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var options = demoUsers.Value;
        if (!options.Enabled)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(options.Password))
        {
            throw new InvalidOperationException("DemoUsers:Enabled is true but DemoUsers:Password is not set.");
        }

        await EnsureUserAsync(options.AnalystEmail, options.Password, Roles.Analyst);
        await EnsureUserAsync(options.AdminEmail, options.Password, Roles.Admin);
    }

    private async Task EnsureUserAsync(string email, string password, string role)
    {
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            CreatedAt = timeProvider.GetUtcNow(),
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Cannot create demo user {email}: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }

        await userManager.AddToRoleAsync(user, role);
        LogDemoUserCreated(logger, email, role);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Schema [app] has pending migrations ({Migrations}); roles and demo users are not seeded. Run: dotnet ef database update --context AppDbContext")]
    private static partial void LogPendingMigrations(ILogger logger, string migrations);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo user {Email} created with role {Role}")]
    private static partial void LogDemoUserCreated(ILogger logger, string email, string role);
}
