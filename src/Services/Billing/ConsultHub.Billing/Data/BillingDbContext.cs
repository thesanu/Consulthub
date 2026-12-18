using ConsultHub.Billing.Domain;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Billing.Data;

public class BillingDbContext(DbContextOptions<BillingDbContext> options) : DbContext(options)
{
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<PaymentOrder> Orders => Set<PaymentOrder>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<CouponRedemption> CouponRedemptions => Set<CouponRedemption>();
    public DbSet<UsageEvent> UsageEvents => Set<UsageEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("billing");
        b.Entity<Plan>(e =>
        {
            e.ToTable("plans");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(60).IsRequired();
            e.Property(x => x.Description).HasMaxLength(300);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        });

        b.Entity<Subscription>(e =>
        {
            e.ToTable("subscriptions");
            e.HasKey(x => x.Id);
            e.Property(x => x.PlanId).HasMaxLength(32).IsRequired();
            e.Property(x => x.Status).HasMaxLength(16).IsRequired();
            e.Property(x => x.Source).HasMaxLength(16).IsRequired();
            e.HasIndex(x => new { x.UserId, x.Status, x.ExpiresAt });
        });

        b.Entity<PaymentOrder>(e =>
        {
            e.ToTable("orders");
            e.HasKey(x => x.Id);
            e.Property(x => x.PlanId).HasMaxLength(32).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Provider).HasMaxLength(16).IsRequired();
            e.Property(x => x.ProviderOrderId).HasMaxLength(64);
            e.Property(x => x.ProviderPaymentId).HasMaxLength(64);
            e.Property(x => x.Status).HasMaxLength(16).IsRequired();
            e.Property(x => x.CouponCode).HasMaxLength(40);
            e.Property(x => x.InvoiceNumber).HasMaxLength(40);
            e.HasIndex(x => x.ProviderOrderId);
            e.HasIndex(x => x.UserId);
        });

        b.Entity<Coupon>(e =>
        {
            e.ToTable("coupons");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.PlanId).HasMaxLength(32);
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<CouponRedemption>(e =>
        {
            e.ToTable("coupon_redemptions");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.CouponId, x.UserId });
        });

        b.Entity<UsageEvent>(e =>
        {
            e.ToTable("usage_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Kind).HasMaxLength(16).IsRequired();
            e.Property(x => x.ConsultantId).HasMaxLength(32).IsRequired();
            e.Property(x => x.Model).HasMaxLength(64).IsRequired();
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
            e.HasIndex(x => x.CreatedAt);
        });
    }
}
