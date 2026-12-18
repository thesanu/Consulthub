using System.Text.Json;
using ConsultHub.Billing.Data;
using ConsultHub.Billing.Domain;
using ConsultHub.Logic.Billing;
using ConsultHub.Logic.Payments;
using ConsultHub.Shared.Errors;
using ConsultHub.Shared.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ConsultHub.Billing.Services;

public sealed record PlanDto(string Id, string Name, string Description, long PricePaise, string Currency, int DurationDays, PlanEntitlements Entitlements, bool IsActive, int SortOrder);
public sealed record UsageDto(int MessagesToday, int ReportsThisMonth);
public sealed record SubscriptionDto(string PlanId, string PlanName, string Status, DateTime? StartedAt, DateTime? ExpiresAt, PlanEntitlements Entitlements, UsageDto Usage);
public sealed record CheckoutRequest(string? PlanId, string? CouponCode);
public sealed record CheckoutResponse(Guid OrderId, bool Activated, string Provider, string? ProviderOrderId, string? KeyId, long AmountPaise, long ListPricePaise, string Currency, string PlanName);
public sealed record VerifyPaymentRequest(Guid OrderId, string? RazorpayPaymentId, string? RazorpaySignature);
public sealed record MockConfirmRequest(Guid OrderId);
public sealed record CouponValidateRequest(string? Code, string? PlanId);
public sealed record CouponPreview(bool Valid, string? ErrorCode, string? Message, long FinalPricePaise, int TrialDays);
public sealed record PaymentDto(Guid Id, string PlanId, long AmountPaise, string Currency, string Status, string? InvoiceNumber, string? CouponCode, DateTime CreatedAt, DateTime? PaidAt);
public sealed record CheckRequest(Guid UserId, string? Kind, string? ConsultantId);
public sealed record CheckResponse(bool Allowed, string? Code, string? Message, string PlanId, string ChatModel, string ReportModel, int MaxReplyTokens, int HistoryMessages, bool WebResearch = false, bool Voice = false);
public sealed record UsageRequest(Guid UserId, string? Kind, string? ConsultantId, string? Model, int InputTokens, int OutputTokens);

public sealed class BillingService(
    BillingDbContext db,
    IPaymentGateway gateway,
    IOptions<RazorpayOptions> razorpay,
    IOptions<BillingOptions> billingOptions,
    TimeProvider clock,
    NotifyClient notify,
    ILogger<BillingService> logger)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private static readonly Dictionary<string, string> CouponMessages = new()
    {
        ["coupon_invalid"] = "That coupon code is not valid.",
        ["coupon_expired"] = "That coupon has expired.",
        ["coupon_exhausted"] = "That coupon has been fully redeemed.",
        ["coupon_not_applicable"] = "That coupon does not apply to this plan.",
        ["coupon_already_used"] = "You have already used that coupon."
    };

    // ---------------------------------------------------------------- plans & subscription
    public static PlanDto ToDto(Plan p) => new(p.Id, p.Name, p.Description, p.PricePaise, p.Currency, p.DurationDays,
        PlanEntitlements.Parse(p.EntitlementsJson), p.IsActive, p.SortOrder);

    public async Task<IReadOnlyList<PlanDto>> ListPublicPlansAsync(CancellationToken ct) =>
        (await db.Plans.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.SortOrder).ToListAsync(ct)).Select(ToDto).ToList();

    private async Task<(Plan Plan, Subscription? Sub)> GetCurrentAsync(Guid userId, CancellationToken ct)
    {
        var now = Now;
        var sub = await db.Subscriptions.AsNoTracking()
            .Where(s => s.UserId == userId && s.Status == SubscriptionStatus.Active && s.ExpiresAt > now)
            .OrderByDescending(s => s.ExpiresAt).FirstOrDefaultAsync(ct);
        var planId = sub?.PlanId ?? "free";
        var plan = await db.Plans.AsNoTracking().SingleOrDefaultAsync(p => p.Id == planId, ct)
                   ?? await db.Plans.AsNoTracking().SingleAsync(p => p.Id == "free", ct);
        return (plan, sub);
    }

    private async Task<UsageDto> GetUsageAsync(Guid userId, CancellationToken ct)
    {
        var now = Now;
        var today = now.Date;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var messages = await db.UsageEvents.CountAsync(e => e.UserId == userId && e.Kind == "message" && e.CreatedAt >= today, ct);
        var reports = await db.UsageEvents.CountAsync(e => e.UserId == userId && e.Kind == "report" && e.CreatedAt >= monthStart, ct);
        return new UsageDto(messages, reports);
    }

    public async Task<SubscriptionDto> GetMySubscriptionAsync(Guid userId, CancellationToken ct)
    {
        var (plan, sub) = await GetCurrentAsync(userId, ct);
        return new SubscriptionDto(plan.Id, plan.Name, sub is null ? "free" : "active", sub?.StartedAt, sub?.ExpiresAt,
            PlanEntitlements.Parse(plan.EntitlementsJson), await GetUsageAsync(userId, ct));
    }

    public async Task<IReadOnlyList<PaymentDto>> ListMyPaymentsAsync(Guid userId, CancellationToken ct) =>
        await db.Orders.AsNoTracking().Where(o => o.UserId == userId && o.Status != OrderStatus.Created)
            .OrderByDescending(o => o.CreatedAt).Take(50)
            .Select(o => new PaymentDto(o.Id, o.PlanId, o.AmountPaise, o.Currency, o.Status, o.InvoiceNumber, o.CouponCode, o.CreatedAt, o.PaidAt))
            .ToListAsync(ct);

    // ---------------------------------------------------------------- internal: entitlements & usage
    public async Task<CheckResponse> CheckAsync(CheckRequest request, CancellationToken ct)
    {
        var kind = ParseKind(request.Kind);
        var (plan, _) = await GetCurrentAsync(request.UserId, ct);
        var ent = PlanEntitlements.Parse(plan.EntitlementsJson);
        var usage = await GetUsageAsync(request.UserId, ct);
        var decision = EntitlementChecker.Check(ent, kind, request.ConsultantId ?? "", usage.MessagesToday, usage.ReportsThisMonth);
        return new CheckResponse(decision.Allowed, decision.Code, decision.Message, plan.Id, ent.ChatModel, ent.ReportModel, ent.MaxReplyTokens, ent.HistoryMessages, ent.WebResearch, ent.Voice);
    }

    public async Task RecordUsageAsync(UsageRequest request, CancellationToken ct)
    {
        var kind = ParseKind(request.Kind);
        var model = string.IsNullOrWhiteSpace(request.Model) ? "unknown" : request.Model!;
        var input = Math.Max(0, request.InputTokens);
        var output = Math.Max(0, request.OutputTokens);
        db.UsageEvents.Add(new UsageEvent
        {
            UserId = request.UserId,
            Kind = kind == UsageKind.Report ? "report" : kind == UsageKind.Voice ? "voice" : "message",
            ConsultantId = request.ConsultantId ?? "",
            Model = model,
            InputTokens = input,
            OutputTokens = output,
            CostMicros = ModelPricing.CostMicros(model, input, output),
            CreatedAt = Now
        });
        await db.SaveChangesAsync(ct);
    }

    private static UsageKind ParseKind(string? kind) => kind?.ToLowerInvariant() switch
    {
        "message" => UsageKind.Message,
        "report" => UsageKind.Report,
        "voice" => UsageKind.Voice,
        _ => throw AppException.BadRequest("validation_failed", "kind must be 'message' or 'report'.")
    };

    // ---------------------------------------------------------------- coupons
    private async Task<(Coupon? Coupon, CouponEvaluation Eval)> EvaluateCouponAsync(Guid userId, string code, Plan plan, CancellationToken ct)
    {
        var normalized = code.Trim().ToUpperInvariant();
        var coupon = await db.Coupons.AsNoTracking().SingleOrDefaultAsync(c => c.Code == normalized, ct);
        if (coupon is null) return (null, CouponEvaluation.Invalid("coupon_invalid", plan.PricePaise));

        var used = await db.CouponRedemptions.AnyAsync(r => r.CouponId == coupon.Id && r.UserId == userId, ct);
        var info = new CouponInfo(coupon.Code, coupon.Type, coupon.Value, coupon.MaxRedemptions, coupon.Redeemed,
            coupon.ValidFrom, coupon.ValidTo, coupon.PlanId, coupon.Active);
        return (coupon, CouponMath.Evaluate(info, plan.Id, plan.PricePaise, Now, used));
    }

    public async Task<CouponPreview> ValidateCouponAsync(Guid userId, CouponValidateRequest request, CancellationToken ct)
    {
        var plan = await FindPurchasablePlanAsync(request.PlanId, ct);
        if (string.IsNullOrWhiteSpace(request.Code)) throw AppException.BadRequest("validation_failed", "Enter a coupon code.");
        var (_, eval) = await EvaluateCouponAsync(userId, request.Code, plan, ct);
        return new CouponPreview(eval.Valid, eval.ErrorCode, eval.ErrorCode is null ? null : CouponMessages.GetValueOrDefault(eval.ErrorCode), eval.FinalPricePaise, eval.TrialDays);
    }

    private async Task<Plan> FindPurchasablePlanAsync(string? planId, CancellationToken ct)
    {
        var plan = await db.Plans.SingleOrDefaultAsync(p => p.Id == planId && p.IsActive, ct)
                   ?? throw AppException.NotFound("plan_not_found", "That plan does not exist.");
        if (plan.PricePaise <= 0) throw AppException.BadRequest("plan_not_purchasable", "The free plan does not need payment.");
        return plan;
    }

    // ---------------------------------------------------------------- checkout
    public async Task<CheckoutResponse> CheckoutAsync(Guid userId, CheckoutRequest request, CancellationToken ct)
    {
        var plan = await FindPurchasablePlanAsync(request.PlanId, ct);
        long amount = plan.PricePaise;
        var trialDays = 0;
        string? couponCode = null;

        if (!string.IsNullOrWhiteSpace(request.CouponCode))
        {
            var (coupon, eval) = await EvaluateCouponAsync(userId, request.CouponCode, plan, ct);
            if (!eval.Valid)
                throw AppException.BadRequest(eval.ErrorCode!, CouponMessages.GetValueOrDefault(eval.ErrorCode!, "That coupon cannot be used."));
            amount = eval.FinalPricePaise;
            trialDays = eval.TrialDays;
            couponCode = coupon!.Code;
        }

        var order = new PaymentOrder
        {
            UserId = userId, PlanId = plan.Id, ListPricePaise = plan.PricePaise, AmountPaise = amount,
            Currency = plan.Currency, CouponCode = couponCode, TrialDays = trialDays, CreatedAt = Now
        };

        if (amount == 0)
        {
            order.Provider = "free";
            db.Orders.Add(order);
            await ActivateAsync(order, plan, ct);
            return new CheckoutResponse(order.Id, true, "free", null, null, 0, plan.PricePaise, plan.Currency, plan.Name);
        }

        if (gateway.Name == "mock" && !billingOptions.Value.AllowMockPayments)
            throw new AppException(503, "payments_not_configured", "Online payments are not available yet.");

        var providerOrder = await gateway.CreateOrderAsync(amount, plan.Currency, order.Id.ToString("N"), ct);
        order.Provider = gateway.Name;
        order.ProviderOrderId = providerOrder.Id;
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return new CheckoutResponse(order.Id, false, gateway.Name, providerOrder.Id, gateway.KeyId, amount, plan.PricePaise, plan.Currency, plan.Name);
    }

    public async Task<SubscriptionDto> VerifyPaymentAsync(Guid userId, VerifyPaymentRequest request, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == request.OrderId && o.UserId == userId, ct)
                    ?? throw AppException.NotFound("order_not_found", "Order not found.");

        if (order.Status == OrderStatus.Created)
        {
            if (order.Provider != "razorpay" || order.ProviderOrderId is null
                || !RazorpaySignature.VerifyPayment(order.ProviderOrderId, request.RazorpayPaymentId ?? "", request.RazorpaySignature ?? "", razorpay.Value.KeySecret))
            {
                throw AppException.BadRequest("invalid_signature", "We could not verify this payment.");
            }
            order.ProviderPaymentId = request.RazorpayPaymentId;
            await ActivateAsync(order, await db.Plans.SingleAsync(p => p.Id == order.PlanId, ct), ct);
        }
        return await GetMySubscriptionAsync(userId, ct);
    }

    public async Task<SubscriptionDto> MockConfirmAsync(Guid userId, MockConfirmRequest request, CancellationToken ct)
    {
        if (!billingOptions.Value.AllowMockPayments) throw AppException.NotFound("not_found", "Not found.");
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == request.OrderId && o.UserId == userId && o.Provider == "mock", ct)
                    ?? throw AppException.NotFound("order_not_found", "Order not found.");
        if (order.Status == OrderStatus.Created)
        {
            order.ProviderPaymentId = "pay_mock_" + Guid.NewGuid().ToString("N")[..14];
            await ActivateAsync(order, await db.Plans.SingleAsync(p => p.Id == order.PlanId, ct), ct);
        }
        return await GetMySubscriptionAsync(userId, ct);
    }

    /// <summary>Backup path: Razorpay tells us a payment was captured even if the browser never returned.</summary>
    public async Task HandleWebhookAsync(string rawBody, string? signature, CancellationToken ct)
    {
        var secret = razorpay.Value.WebhookSecret;
        if (string.IsNullOrEmpty(secret))
            throw new AppException(503, "webhook_not_configured", "Webhook secret is not configured.");
        if (!RazorpaySignature.VerifyWebhook(rawBody, signature ?? "", secret))
            throw AppException.BadRequest("invalid_signature", "Invalid webhook signature.");

        string? providerOrderId = null, paymentId = null;
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            var root = doc.RootElement;
            var ev = root.GetProperty("event").GetString();
            if (ev is not ("payment.captured" or "order.paid")) return;
            var entity = root.GetProperty("payload").GetProperty("payment").GetProperty("entity");
            providerOrderId = entity.GetProperty("order_id").GetString();
            paymentId = entity.GetProperty("id").GetString();
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return; // signed but not a payment event we handle
        }

        var order = await db.Orders.SingleOrDefaultAsync(o => o.ProviderOrderId == providerOrderId, ct);
        if (order is null || order.Status != OrderStatus.Created) return;

        order.ProviderPaymentId = paymentId;
        await ActivateAsync(order, await db.Plans.SingleAsync(p => p.Id == order.PlanId, ct), ct);
        logger.LogInformation("Order {OrderId} activated from webhook.", order.Id);
    }

    /// <summary>
    /// Marks the order paid and starts the subscription. A new purchase replaces any active subscription immediately
    /// (no proration); the unused time of the old plan is not carried over.
    /// </summary>
    private async Task ActivateAsync(PaymentOrder order, Plan plan, CancellationToken ct)
    {
        var now = Now;
        var existing = await db.Subscriptions.Where(s => s.UserId == order.UserId && s.Status == SubscriptionStatus.Active).ToListAsync(ct);
        foreach (var old in existing)
        {
            old.Status = SubscriptionStatus.Cancelled;
            if (old.ExpiresAt > now) old.ExpiresAt = now;
        }

        var days = order.TrialDays > 0 ? order.TrialDays : plan.DurationDays;
        var sub = new Subscription
        {
            UserId = order.UserId, PlanId = plan.Id, StartedAt = now, ExpiresAt = now.AddDays(days),
            Source = order.TrialDays > 0 ? "trial" : order.AmountPaise == 0 ? "free_coupon" : "payment"
        };
        db.Subscriptions.Add(sub);

        order.Status = OrderStatus.Paid;
        order.PaidAt = now;
        order.SubscriptionId = sub.Id;
        order.InvoiceNumber ??= $"INV-{now:yyyyMM}-{order.Id.ToString("N")[..8].ToUpperInvariant()}";

        if (order.CouponCode is not null)
        {
            var coupon = await db.Coupons.SingleOrDefaultAsync(c => c.Code == order.CouponCode, ct);
            if (coupon is not null)
            {
                coupon.Redeemed++;
                db.CouponRedemptions.Add(new CouponRedemption { CouponId = coupon.Id, UserId = order.UserId, At = now });
            }
        }
        await db.SaveChangesAsync(ct);

        var paid = order.AmountPaise > 0;
        await notify.NotifyAsync(new NotifyRequest(order.UserId, paid ? "payment_receipt" : "plan_activated",
            new Dictionary<string, string>
            {
                ["plan"] = plan.Name,
                ["amount"] = paid ? $"Rs {order.AmountPaise / 100m:0.##}" : "free",
                ["invoice"] = order.InvoiceNumber ?? "",
                ["until"] = sub.ExpiresAt.ToString("d MMM yyyy")
            }, "/plans"));
    }

    // ---------------------------------------------------------------- admin
    public sealed record PlanCount(string PlanId, int Count);
    public sealed record ModelUsage(string Model, int Calls, long InputTokens, long OutputTokens, long CostMicros);
    public sealed record DailyUsage(DateTime Day, int Calls, long CostMicros);
    public sealed record AdminSummary(
        int ActiveUsers30d, IReadOnlyList<PlanCount> ActiveSubscriptions, long RevenuePaise30d, long RefundedPaise30d,
        IReadOnlyList<ModelUsage> UsageByModel, IReadOnlyList<DailyUsage> UsageByDay);

    public async Task<AdminSummary> GetSummaryAsync(CancellationToken ct)
    {
        var now = Now;
        var since30 = now.AddDays(-30);
        var since14 = now.Date.AddDays(-13);

        var activeUsers = await db.UsageEvents.Where(e => e.CreatedAt >= since30).Select(e => e.UserId).Distinct().CountAsync(ct);
        var subs = await db.Subscriptions.Where(s => s.Status == SubscriptionStatus.Active && s.ExpiresAt > now)
            .GroupBy(s => s.PlanId).Select(g => new PlanCount(g.Key, g.Count())).ToListAsync(ct);
        var revenue = await db.Orders.Where(o => o.Status == OrderStatus.Paid && o.PaidAt >= since30).SumAsync(o => (long?)o.AmountPaise, ct) ?? 0;
        var refunded = await db.Orders.Where(o => o.Status == OrderStatus.Refunded && o.PaidAt >= since30).SumAsync(o => (long?)o.AmountPaise, ct) ?? 0;
        var byModel = await db.UsageEvents.Where(e => e.CreatedAt >= since30).GroupBy(e => e.Model)
            .Select(g => new ModelUsage(g.Key, g.Count(), g.Sum(e => (long)e.InputTokens), g.Sum(e => (long)e.OutputTokens), g.Sum(e => e.CostMicros))).ToListAsync(ct);
        var byDay = await db.UsageEvents.Where(e => e.CreatedAt >= since14).GroupBy(e => e.CreatedAt.Date)
            .Select(g => new DailyUsage(g.Key, g.Count(), g.Sum(e => e.CostMicros))).OrderBy(d => d.Day).ToListAsync(ct);

        return new AdminSummary(activeUsers, subs, revenue, refunded, byModel, byDay);
    }

    public async Task<IReadOnlyList<PlanDto>> ListAllPlansAsync(CancellationToken ct) =>
        (await db.Plans.AsNoTracking().OrderBy(p => p.SortOrder).ToListAsync(ct)).Select(ToDto).ToList();

    public sealed record UpdatePlanRequest(string? Name, string? Description, long PricePaise, int DurationDays, PlanEntitlements? Entitlements, bool IsActive, int SortOrder);

    public async Task<PlanDto> UpdatePlanAsync(string id, UpdatePlanRequest r, CancellationToken ct)
    {
        var plan = await db.Plans.SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw AppException.NotFound("plan_not_found", "Plan not found.");
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 60) throw AppException.BadRequest("validation_failed", "Plan name is required (max 60 characters).");
        if (r.PricePaise < 0 || r.PricePaise > 10_000_000) throw AppException.BadRequest("validation_failed", "Price is out of range.");
        if (r.DurationDays is < 1 or > 36500) throw AppException.BadRequest("validation_failed", "Duration must be between 1 and 36500 days.");
        var e = r.Entitlements ?? throw AppException.BadRequest("validation_failed", "Entitlements are required.");
        if (e.DailyMessages is < 0 or > 10000 || e.MonthlyReports is < 0 or > 1000 || e.MaxReplyTokens is < 100 or > 8000 || e.HistoryMessages is < 2 or > 100
            || e.Consultants.Count == 0 || string.IsNullOrWhiteSpace(e.ChatModel) || string.IsNullOrWhiteSpace(e.ReportModel))
            throw AppException.BadRequest("validation_failed", "Entitlement values are out of range.");
        if (id == "free" && r.PricePaise != 0) throw AppException.BadRequest("validation_failed", "The free plan must cost 0.");

        plan.Name = r.Name.Trim();
        plan.Description = (r.Description ?? "").Trim();
        plan.PricePaise = r.PricePaise;
        plan.DurationDays = r.DurationDays;
        plan.EntitlementsJson = e.ToJson();
        plan.IsActive = id == "free" || r.IsActive;
        plan.SortOrder = r.SortOrder;
        await db.SaveChangesAsync(ct);
        return ToDto(plan);
    }

    public sealed record CouponDto(Guid Id, string Code, string Type, int Value, int MaxRedemptions, int Redeemed, DateTime? ValidFrom, DateTime? ValidTo, string? PlanId, bool Active);
    public sealed record CreateCouponRequest(string? Code, string? Type, int Value, int MaxRedemptions, DateTime? ValidFrom, DateTime? ValidTo, string? PlanId);

    private static CouponDto ToDto(Coupon c) => new(c.Id, c.Code, c.Type.ToString(), c.Value, c.MaxRedemptions, c.Redeemed, c.ValidFrom, c.ValidTo, c.PlanId, c.Active);

    public async Task<IReadOnlyList<CouponDto>> ListCouponsAsync(CancellationToken ct) =>
        (await db.Coupons.AsNoTracking().OrderBy(c => c.Code).ToListAsync(ct)).Select(ToDto).ToList();

    public async Task<CouponDto> CreateCouponAsync(CreateCouponRequest r, CancellationToken ct)
    {
        var code = r.Code?.Trim().ToUpperInvariant() ?? "";
        if (code.Length is < 3 or > 40 || !code.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_'))
            throw AppException.BadRequest("validation_failed", "Code must be 3-40 letters, numbers, - or _.");
        if (!Enum.TryParse<CouponType>(r.Type, true, out var type))
            throw AppException.BadRequest("validation_failed", "Type must be Percent, Fixed or TrialDays.");
        if (r.Value < 1 || (type == CouponType.Percent && r.Value > 100))
            throw AppException.BadRequest("validation_failed", "Value is out of range.");
        if (r.PlanId is not null && !await db.Plans.AnyAsync(p => p.Id == r.PlanId, ct))
            throw AppException.BadRequest("validation_failed", "Unknown plan.");
        if (await db.Coupons.AnyAsync(c => c.Code == code, ct))
            throw AppException.Conflict("coupon_exists", "A coupon with that code already exists.");

        var coupon = new Coupon
        {
            Code = code, Type = type, Value = r.Value, MaxRedemptions = Math.Max(0, r.MaxRedemptions),
            ValidFrom = r.ValidFrom?.ToUniversalTime(), ValidTo = r.ValidTo?.ToUniversalTime(), PlanId = r.PlanId
        };
        db.Coupons.Add(coupon);
        await db.SaveChangesAsync(ct);
        return ToDto(coupon);
    }

    public async Task SetCouponActiveAsync(Guid id, bool active, CancellationToken ct)
    {
        var coupon = await db.Coupons.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw AppException.NotFound("not_found", "Coupon not found.");
        coupon.Active = active;
        await db.SaveChangesAsync(ct);
    }

    public sealed record AdminOrderDto(Guid Id, Guid UserId, string PlanId, long AmountPaise, string Provider, string Status, string? CouponCode, string? InvoiceNumber, DateTime CreatedAt);

    public async Task<IReadOnlyList<AdminOrderDto>> ListOrdersAsync(CancellationToken ct) =>
        await db.Orders.AsNoTracking().OrderByDescending(o => o.CreatedAt).Take(100)
            .Select(o => new AdminOrderDto(o.Id, o.UserId, o.PlanId, o.AmountPaise, o.Provider, o.Status, o.CouponCode, o.InvoiceNumber, o.CreatedAt)).ToListAsync(ct);

    public async Task RefundAsync(Guid orderId, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, ct) ?? throw AppException.NotFound("order_not_found", "Order not found.");
        if (order.Status != OrderStatus.Paid) throw AppException.BadRequest("not_refundable", "Only paid orders can be refunded.");

        if (order.Provider == "razorpay")
        {
            if (string.IsNullOrEmpty(order.ProviderPaymentId)) throw AppException.BadRequest("not_refundable", "No payment reference on this order.");
            await gateway.RefundAsync(order.ProviderPaymentId, order.AmountPaise, ct);
        }

        order.Status = OrderStatus.Refunded;
        if (order.SubscriptionId is { } subId)
        {
            var sub = await db.Subscriptions.SingleOrDefaultAsync(s => s.Id == subId, ct);
            if (sub is not null) { sub.Status = SubscriptionStatus.Cancelled; if (sub.ExpiresAt > Now) sub.ExpiresAt = Now; }
        }
        await db.SaveChangesAsync(ct);
        await notify.NotifyAsync(new NotifyRequest(order.UserId, "refund_processed",
            new Dictionary<string, string> { ["amount"] = $"Rs {order.AmountPaise / 100m:0.##}", ["invoice"] = order.InvoiceNumber ?? "" }, "/plans"));
    }
}
