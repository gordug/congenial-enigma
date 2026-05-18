using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AuthApp.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, string>(options)
{
    public DbSet<ApiPersonalAccessToken> ApiPersonalAccessTokens => Set<ApiPersonalAccessToken>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<TrustedApiClient> TrustedApiClients => Set<TrustedApiClient>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.DisplayName)
                .HasMaxLength(200);

            entity.Property(user => user.CreatedAtUtc)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        builder.Entity<ApplicationRole>(entity =>
        {
            entity.Property(role => role.Description)
                .HasMaxLength(400);
        });

        builder.Entity<ApiPersonalAccessToken>(entity =>
        {
            entity.HasKey(token => token.Id);

            entity.Property(token => token.Name)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(token => token.TokenHash)
                .HasMaxLength(512)
                .IsRequired();

            entity.Property(token => token.TokenPrefix)
                .HasMaxLength(16)
                .IsRequired();

            entity.Property(token => token.GrantedRolesCsv)
                .HasMaxLength(500)
                .IsRequired();

            entity.HasIndex(token => token.TokenHash)
                .IsUnique();

            entity.HasIndex(token => new { token.UserId, token.Name });

            entity.HasOne(token => token.User)
                .WithMany(user => user.ApiTokens)
                .HasForeignKey(token => token.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(token => token.CreatedByUser)
                .WithMany()
                .HasForeignKey(token => token.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(token => token.Id);

            entity.Property(token => token.TokenHash)
                .HasMaxLength(512)
                .IsRequired();

            entity.Property(token => token.JwtId)
                .HasMaxLength(64);

            entity.Property(token => token.GrantedRolesCsv)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(token => token.ApiClientId)
                .HasMaxLength(200)
                .IsRequired();

            entity.HasIndex(token => token.TokenHash)
                .IsUnique();

            entity.HasOne(token => token.User)
                .WithMany(user => user.RefreshTokens)
                .HasForeignKey(token => token.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TrustedApiClient>(entity =>
        {
            entity.HasKey(client => client.Id);

            entity.Property(client => client.ClientId)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(client => client.DisplayName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(client => client.BaseAddress)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(client => client.PublicKeyPem)
                .HasMaxLength(16000)
                .IsRequired();

            entity.Property(client => client.KeyId)
                .HasMaxLength(200)
                .IsRequired();

            entity.HasIndex(client => client.ClientId)
                .IsUnique();
        });
    }
}
