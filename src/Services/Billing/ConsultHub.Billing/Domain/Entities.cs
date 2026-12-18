using ConsultHub.Logic.Billing;

namespace ConsultHub.Billing.Domain;

public class Plan
{
    public string Id { get; set; } = string.Empty; // free | plus | pro
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public long PricePaise { get; set; }
    public string Currency { get; set; } = "INR";
    public int DurationDays { get; set; } = 30;
    public string EntitlementsJson { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

public static class SubscriptionStatus
{
    public const string Active = "active";
    public const string Cancelled = "cancelled";
}

public class Subscription
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string PlanId { get; set; } = string.Empty;
    public string Status { get; set; } = SubscriptionStatus.Active;
    public DateTime StartedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string Source { get; set; } = "payment"; // payment | trial | free_coupon
}

public static class OrderStatus
{
    public const string Created = "created";
    public const string Paid = "paid";
    public const string Refunded = "refunded";
}

public class PaymentOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string PlanId { get; set; } = string.Empty;
    public long ListPricePaise { get; set; }
    public long AmountPaise { get; set; }
    public string Currency { get; set; } = "INR";
    public string Provider { get; set; } = "razorpay"; // razorpay | mock | free
    public string? ProviderOrderId { get; set; }
    public string? ProviderPaymentId { get; set; }
    public string Status { get; set; } = OrderStatus.Created;
    public string? CouponCode { get; set; }
    public int TrialDays { get; set; }
    public Guid? SubscriptionId { get; set; }
    public string? InvoiceNumber { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
}

public class Coupon
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty; // stored upper-case
    public CouponType Type { get; set; }
    public int Value { get; set; }
    public int MaxRedemptions { get; set; } // 0 = unlimited
    public int Redeemed { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public string? PlanId { get; set; }
    public bool Active { get; set; } = true;
}

public class CouponRedemption
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CouponId { get; set; }
    public Guid UserId { get; set; }
    public DateTime At { get; set; }
}

public class UsageEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Kind { get; set; } = "message"; // message | report
    public string ConsultantId { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public long CostMicros { get; set; }
    public DateTime CreatedAt { get; set; }
}
