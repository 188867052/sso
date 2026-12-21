using Microsoft.EntityFrameworkCore;
using Sso.Api.Models;

namespace Sso.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<SsoUser> Users => Set<SsoUser>();
    public DbSet<SsoClient> Clients => Set<SsoClient>();
    public DbSet<SsoTicket> Tickets => Set<SsoTicket>();
    public DbSet<SsoSession> Sessions => Set<SsoSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SsoUser>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).HasMaxLength(320).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<SsoClient>(entity =>
        {
            entity.HasKey(x => x.ClientId);
            entity.Property(x => x.ClientId).HasMaxLength(64);
            entity.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.AllowedRedirectPrefixes).HasMaxLength(2000).IsRequired();
        });

        modelBuilder.Entity<SsoTicket>(entity =>
        {
            entity.HasKey(x => x.Ticket);
            entity.Property(x => x.Ticket).HasMaxLength(128);
            entity.Property(x => x.ClientId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(320).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.RedirectUri).HasMaxLength(2000).IsRequired();
            entity.HasIndex(x => x.ExpiresAtUtc);
        });

        modelBuilder.Entity<SsoSession>(entity =>
        {
            entity.HasKey(x => x.TokenHash);
            entity.Property(x => x.TokenHash).HasMaxLength(64);
            entity.Property(x => x.Email).HasMaxLength(320).IsRequired();
            entity.HasIndex(x => x.ExpiresAtUtc);
        });
    }
}
