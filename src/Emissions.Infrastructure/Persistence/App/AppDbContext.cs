using Emissions.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Emissions.Infrastructure.Persistence.App;

/// <summary>
/// Everything the new application owns lives in schema [app] and is created by EF Core migrations:
/// Identity tables, refresh tokens (later: analysis runs, rule audit).
/// The thesis schemas (dbo, es, dm) are mapped by the scaffolded EmissionsDwContext, which has no migrations.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public const string Schema = "app";

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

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
    }
}
