using System.Security.Claims;
using ConsultHub.Billing.Services;
using ConsultHub.Shared.Errors;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Security;

namespace ConsultHub.Billing.Endpoints;

public sealed record ActiveRequest(bool Active);

public static class BillingEndpoints
{
    private static Guid Id(ClaimsPrincipal u) => u.GetUserId() ?? throw AppException.Unauthorized("invalid_token", "Invalid access token.");

    public static IEndpointRouteBuilder MapBillingEndpoints(this IEndpointRouteBuilder app)
    {
        // ---- public ----
        app.MapGet("/plans", async (BillingService s, CancellationToken ct) => Results.Ok(await s.ListPublicPlansAsync(ct)));

        app.MapPost("/webhooks/razorpay", async (HttpRequest request, BillingService s, CancellationToken ct) =>
        {
            using var reader = new StreamReader(request.Body);
            var body = await reader.ReadToEndAsync(ct);
            await s.HandleWebhookAsync(body, request.Headers["X-Razorpay-Signature"].FirstOrDefault(), ct);
            return Results.Ok();
        });

        // ---- signed-in users ----
        var me = app.MapGroup("").RequireAuthorization(JwtAuthExtensions.AuthenticatedPolicy);
        me.MapGet("/me/subscription", async (ClaimsPrincipal u, BillingService s, CancellationToken ct) => Results.Ok(await s.GetMySubscriptionAsync(Id(u), ct)));
        me.MapGet("/me/payments", async (ClaimsPrincipal u, BillingService s, CancellationToken ct) => Results.Ok(await s.ListMyPaymentsAsync(Id(u), ct)));
        me.MapPost("/coupons/validate", async (CouponValidateRequest body, ClaimsPrincipal u, BillingService s, CancellationToken ct) => Results.Ok(await s.ValidateCouponAsync(Id(u), body, ct)));
        me.MapPost("/checkout", async (CheckoutRequest body, ClaimsPrincipal u, BillingService s, CancellationToken ct) => Results.Ok(await s.CheckoutAsync(Id(u), body, ct)));
        me.MapPost("/checkout/verify", async (VerifyPaymentRequest body, ClaimsPrincipal u, BillingService s, CancellationToken ct) => Results.Ok(await s.VerifyPaymentAsync(Id(u), body, ct)));
        me.MapPost("/checkout/mock-confirm", async (MockConfirmRequest body, ClaimsPrincipal u, BillingService s, CancellationToken ct) => Results.Ok(await s.MockConfirmAsync(Id(u), body, ct)));

        // ---- service-to-service (blocked at the gateway) ----
        var internalApi = app.MapGroup("/internal").RequireInternalKey();
        internalApi.MapPost("/entitlements/check", async (CheckRequest body, BillingService s, CancellationToken ct) => Results.Ok(await s.CheckAsync(body, ct)));
        internalApi.MapPost("/usage", async (UsageRequest body, BillingService s, CancellationToken ct) =>
        {
            await s.RecordUsageAsync(body, ct);
            return Results.NoContent();
        });

        // ---- super admin ----
        var admin = app.MapGroup("/admin").RequireAuthorization(JwtAuthExtensions.SuperAdminPolicy);
        admin.MapGet("/summary", async (BillingService s, CancellationToken ct) => Results.Ok(await s.GetSummaryAsync(ct)));
        admin.MapGet("/plans", async (BillingService s, CancellationToken ct) => Results.Ok(await s.ListAllPlansAsync(ct)));
        admin.MapPut("/plans/{id}", async (string id, BillingService.UpdatePlanRequest body, BillingService s, CancellationToken ct) => Results.Ok(await s.UpdatePlanAsync(id, body, ct)));
        admin.MapGet("/coupons", async (BillingService s, CancellationToken ct) => Results.Ok(await s.ListCouponsAsync(ct)));
        admin.MapPost("/coupons", async (BillingService.CreateCouponRequest body, BillingService s, CancellationToken ct) => Results.Ok(await s.CreateCouponAsync(body, ct)));
        admin.MapPatch("/coupons/{id:guid}", async (Guid id, ActiveRequest body, BillingService s, CancellationToken ct) =>
        {
            await s.SetCouponActiveAsync(id, body.Active, ct);
            return Results.NoContent();
        });
        admin.MapGet("/orders", async (BillingService s, CancellationToken ct) => Results.Ok(await s.ListOrdersAsync(ct)));
        admin.MapPost("/orders/{id:guid}/refund", async (Guid id, BillingService s, CancellationToken ct) =>
        {
            await s.RefundAsync(id, ct);
            return Results.NoContent();
        });

        return app;
    }
}
