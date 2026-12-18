using ConsultHub.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Core.Data;

public class CoreDbContext(DbContextOptions<CoreDbContext> options) : DbContext(options)
{
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<Consent> Consents => Set<Consent>();
    public DbSet<ConsentEvent> ConsentEvents => Set<ConsentEvent>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrganizationMember> OrganizationMembers => Set<OrganizationMember>();
    public DbSet<Feedback> Feedback => Set<Feedback>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("core");
        b.Entity<Profile>(e =>
        {
            e.ToTable("profiles");
            e.HasKey(x => x.UserId);
            e.Property(x => x.AgeGroup).HasMaxLength(16);
            e.Property(x => x.Stage).HasMaxLength(40);
            e.Property(x => x.EducationLevel).HasMaxLength(80);
            e.Property(x => x.Institution).HasMaxLength(120);
            e.Property(x => x.FieldOfStudy).HasMaxLength(120);
            e.Property(x => x.Occupation).HasMaxLength(120);
            e.Property(x => x.City).HasMaxLength(80);
            e.Property(x => x.Goals).HasMaxLength(1000);
            e.Property(x => x.Interests).HasMaxLength(500);
        });

        b.Entity<Consent>(e =>
        {
            e.ToTable("consents");
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasMaxLength(32).IsRequired();
            e.Property(x => x.Version).HasMaxLength(16).IsRequired();
            e.HasIndex(x => new { x.UserId, x.Type }).IsUnique();
        });

        b.Entity<ConsentEvent>(e =>
        {
            e.ToTable("consent_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasMaxLength(32).IsRequired();
            e.Property(x => x.Version).HasMaxLength(16).IsRequired();
            e.HasIndex(x => x.UserId);
        });

        b.Entity<Organization>(e =>
        {
            e.ToTable("organizations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Type).HasMaxLength(16).IsRequired();
            e.HasIndex(x => x.OwnerUserId);
        });

        b.Entity<OrganizationMember>(e =>
        {
            e.ToTable("organization_members");
            e.HasKey(x => x.Id);
            e.Property(x => x.Email).HasMaxLength(320).IsRequired();
            e.Property(x => x.Role).HasMaxLength(16).IsRequired();
            e.Property(x => x.Status).HasMaxLength(16).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.Email }).IsUnique();
            e.HasIndex(x => x.Email);
            e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Feedback>(e =>
        {
            e.ToTable("feedback");
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasMaxLength(16).IsRequired();
            e.Property(x => x.Message).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Status).HasMaxLength(16).IsRequired();
            e.Property(x => x.Email).HasMaxLength(320);
            e.HasIndex(x => x.CreatedAt);
        });
    }
}
