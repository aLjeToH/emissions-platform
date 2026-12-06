using Emissions.Domain.Analysis;
using Emissions.Domain.Rules;
using Emissions.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Emissions.Infrastructure.Persistence.App;

/// <summary>
/// Everything the new application owns lives in schema [app] and is created by EF Core migrations:
/// Identity tables, refresh tokens, analysis runs and the rule audit log.
/// The thesis schemas (dbo, es, dm) are mapped by the scaffolded EmissionsDwContext, which has no migrations.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public const string Schema = "app";

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<AnalysisRun> AnalysisRuns => Set<AnalysisRun>();

    public DbSet<RuleAuditEntry> RuleAudit => Set<RuleAuditEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schema);

        builder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("RefreshTokens");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.UserId).HasMaxLength(450);
            entity.Property(t => t.TokenHash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
            entity.Property(t => t.ReplacedByTokenHash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
            entity.Property(t => t.RevokedReason).HasMaxLength(20);
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => t.UserId);
            entity.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AnalysisRun>(entity =>
        {
            entity.ToTable("AnalysisRuns");
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(r => r.RequestedBy).HasMaxLength(450);
            entity.Property(r => r.Error).HasMaxLength(AnalysisRun.MaxErrorLength);
            entity.Ignore(r => r.IsActive);

            // At most one active (queued or running) run per year, enforced by the database:
            // two simultaneous POSTs for the same year cannot both get in.
            entity.HasIndex(r => r.Year)
                .IsUnique()
                .HasFilter("[Status] IN (N'Queued', N'Running')")
                .HasDatabaseName("UX_AnalysisRuns_Year_Active");
            entity.HasIndex(r => r.CreatedAt);
        });

        builder.Entity<RuleAuditEntry>(entity =>
        {
            entity.ToTable("RuleAudit");
            entity.HasKey(a => a.Id);
            entity.Property(a => a.RuleCode).HasMaxLength(20);
            entity.Property(a => a.Action).HasConversion<string>().HasMaxLength(20);
            entity.Property(a => a.ChangedBy).HasMaxLength(450);
            entity.Property(a => a.ChangedByEmail).HasMaxLength(256);
            entity.HasIndex(a => new { a.RuleId, a.ChangedAt });
            entity.HasIndex(a => a.ChangedAt);
        });
    }
}
