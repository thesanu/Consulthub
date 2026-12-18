using ConsultHub.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Notifications.Data;

public class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public DbSet<InAppNotification> InApp => Set<InAppNotification>();
    public DbSet<NotificationPreference> Preferences => Set<NotificationPreference>();
    public DbSet<DeviceToken> Devices => Set<DeviceToken>();
    public DbSet<DeliveryLog> Deliveries => Set<DeliveryLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("notifications");

        b.Entity<InAppNotification>(e =>
        {
            e.ToTable("in_app_notifications");
            e.HasKey(x => x.Id);
            e.Property(x => x.Kind).HasMaxLength(40).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Body).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Link).HasMaxLength(300);
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
        });

        b.Entity<NotificationPreference>(e =>
        {
            e.ToTable("preferences");
            e.HasKey(x => x.UserId);
        });

        b.Entity<DeviceToken>(e =>
        {
            e.ToTable("device_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.Token).HasMaxLength(512).IsRequired();
            e.Property(x => x.Platform).HasMaxLength(16).IsRequired();
            e.HasIndex(x => x.Token).IsUnique();
            e.HasIndex(x => x.UserId);
        });

        b.Entity<DeliveryLog>(e =>
        {
            e.ToTable("deliveries");
            e.HasKey(x => x.Id);
            e.Property(x => x.Kind).HasMaxLength(40).IsRequired();
            e.Property(x => x.Channel).HasMaxLength(16).IsRequired();
            e.Property(x => x.Provider).HasMaxLength(24).IsRequired();
            e.Property(x => x.Status).HasMaxLength(16).IsRequired();
            e.Property(x => x.Error).HasMaxLength(300);
            e.HasIndex(x => x.CreatedAt);
        });
    }
}
