using ConsultHub.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Identity.Data;

public class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<EmailToken> EmailTokens => Set<EmailToken>();
    public DbSet<PhoneChallenge> PhoneChallenges => Set<PhoneChallenge>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("identity");
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Email).HasMaxLength(320).IsRequired();
            e.Property(x => x.NormalizedEmail).HasMaxLength(320).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Role).HasMaxLength(32).IsRequired();
            e.Property(x => x.GoogleSubject).HasMaxLength(64);
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
            e.HasIndex(x => x.GoogleSubject).IsUnique().HasFilter("\"GoogleSubject\" IS NOT NULL");
            e.Property(x => x.AppleSubject).HasMaxLength(128);
            e.Property(x => x.FacebookSubject).HasMaxLength(64);
            e.Property(x => x.PhoneNumber).HasMaxLength(20);
            // Unique indexes on nullable columns: SQL Server adds a "not null" filter automatically and PostgreSQL ignores NULLs.
            e.HasIndex(x => x.AppleSubject).IsUnique();
            e.HasIndex(x => x.FacebookSubject).IsUnique();
            e.HasIndex(x => x.PhoneNumber).IsUnique();
            e.Ignore(x => x.IsEmailVerified);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.CreatedByIp).HasMaxLength(64);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmailToken>(e =>
        {
            e.ToTable("email_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.Purpose).HasMaxLength(32).IsRequired();
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PhoneChallenge>(e =>
        {
            e.ToTable("phone_challenges");
            e.HasKey(x => x.Phone);
            e.Property(x => x.Phone).HasMaxLength(20);
        });
    }
}
