using System.Security.Claims;
using ConsultHub.Notifications.Services;
using ConsultHub.Shared.Errors;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Security;

namespace ConsultHub.Notifications.Endpoints;

public static class NotificationEndpoints
{
    private static Guid Id(ClaimsPrincipal u) => u.GetUserId() ?? throw AppException.Unauthorized("invalid_token", "Invalid access token.");

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("").RequireAuthorization(JwtAuthExtensions.AuthenticatedPolicy);

        api.MapGet("/notifications", async (ClaimsPrincipal u, NotificationService s, CancellationToken ct) => Results.Ok(await s.ListAsync(Id(u), ct)));
        api.MapPost("/notifications/{id:guid}/read", async (Guid id, ClaimsPrincipal u, NotificationService s, CancellationToken ct) =>
        {
            await s.MarkReadAsync(Id(u), id, ct);
            return Results.NoContent();
        });
        api.MapPost("/notifications/read-all", async (ClaimsPrincipal u, NotificationService s, CancellationToken ct) =>
        {
            await s.MarkAllReadAsync(Id(u), ct);
            return Results.NoContent();
        });
        // Sends a test message to yourself on every channel you enabled (handy to verify email/SMS/push setup).
        api.MapPost("/notifications/test", (ClaimsPrincipal u, NotificationQueue queue) =>
        {
            queue.TryEnqueue(new NotifyRequest(Id(u), "test"));
            return Results.Accepted();
        });

        api.MapGet("/notifications/preferences", async (ClaimsPrincipal u, NotificationService s, CancellationToken ct) => Results.Ok(await s.GetPreferencesAsync(Id(u), ct)));
        api.MapPut("/notifications/preferences", async (PreferencesRequest body, ClaimsPrincipal u, NotificationService s, CancellationToken ct) => Results.Ok(await s.SavePreferencesAsync(Id(u), body, ct)));
        api.MapPost("/notifications/devices", async (DeviceRequest body, ClaimsPrincipal u, NotificationService s, CancellationToken ct) =>
        {
            await s.RegisterDeviceAsync(Id(u), body, ct);
            return Results.NoContent();
        });
        api.MapDelete("/notifications/devices", async (DeviceRequest body, ClaimsPrincipal u, NotificationService s, CancellationToken ct) =>
        {
            await s.RemoveDeviceAsync(Id(u), body.Token, ct);
            return Results.NoContent();
        });

        // Service-to-service (blocked at the gateway).
        app.MapPost("/internal/notify", (NotifyRequest body, NotificationQueue queue) =>
            body.UserId == Guid.Empty || string.IsNullOrWhiteSpace(body.Kind) || body.Kind.Length > 40
                ? Results.BadRequest()
                : queue.TryEnqueue(body) ? Results.Accepted() : Results.StatusCode(503)).RequireInternalKey();

        return app;
    }
}
