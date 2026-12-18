using System.Security.Claims;
using ConsultHub.Core.Services;
using ConsultHub.Shared.Errors;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Security;

namespace ConsultHub.Core.Endpoints;

public sealed record StatusRequest(string? Status);

public static class CoreEndpoints
{
    private static Guid Id(ClaimsPrincipal u) => u.GetUserId() ?? throw AppException.Unauthorized("invalid_token", "Invalid access token.");

    public static IEndpointRouteBuilder MapCoreEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("").RequireAuthorization(JwtAuthExtensions.AuthenticatedPolicy);

        api.MapGet("/profile", async (ClaimsPrincipal u, CoreService s, CancellationToken ct) => Results.Ok(await s.GetProfileAsync(Id(u), ct)));
        api.MapPut("/profile", async (ProfileDto body, ClaimsPrincipal u, CoreService s, CancellationToken ct) => Results.Ok(await s.SaveProfileAsync(Id(u), body, ct)));

        api.MapGet("/consents", async (ClaimsPrincipal u, CoreService s, CancellationToken ct) => Results.Ok(await s.GetConsentsAsync(Id(u), ct)));
        api.MapPost("/consents", async (ConsentRequest body, ClaimsPrincipal u, CoreService s, CancellationToken ct) =>
        {
            await s.SetConsentAsync(Id(u), body, ct);
            return Results.NoContent();
        });

        api.MapPost("/organizations", async (CreateOrganizationRequest body, ClaimsPrincipal u, CoreService s, CancellationToken ct) =>
            Results.Ok(await s.CreateOrganizationAsync(Id(u), u.GetRole() ?? "", body, ct)));
        api.MapGet("/organizations", async (ClaimsPrincipal u, CoreService s, CancellationToken ct) =>
            Results.Ok(await s.ListMyOrganizationsAsync(Id(u), u.FindFirst("email")?.Value ?? "", ct)));
        api.MapGet("/organizations/{id:guid}/members", async (Guid id, ClaimsPrincipal u, CoreService s, CancellationToken ct) =>
            Results.Ok(await s.ListMembersAsync(Id(u), id, ct)));
        api.MapPost("/organizations/{id:guid}/members", async (Guid id, AddMemberRequest body, ClaimsPrincipal u, CoreService s, CancellationToken ct) =>
            Results.Ok(await s.AddMemberAsync(Id(u), id, body, ct)));

        api.MapPost("/feedback", async (FeedbackRequest body, ClaimsPrincipal u, CoreService s, CancellationToken ct) =>
        {
            await s.SubmitFeedbackAsync(Id(u), u.FindFirst("email")?.Value, body, ct);
            return Results.NoContent();
        });

        var admin = app.MapGroup("/admin").RequireAuthorization(JwtAuthExtensions.SuperAdminPolicy);
        admin.MapGet("/feedback", async (CoreService s, CancellationToken ct) => Results.Ok(await s.ListFeedbackAsync(ct)));
        admin.MapPatch("/feedback/{id:guid}", async (Guid id, StatusRequest body, CoreService s, CancellationToken ct) =>
        {
            await s.SetFeedbackStatusAsync(id, body.Status, ct);
            return Results.NoContent();
        });

        admin.MapGet("/integrations", async (IntegrationsService s, CancellationToken ct) => Results.Ok(await s.GetAsync(ct)));

        // Service-to-service (blocked at the gateway).
        app.MapGet("/internal/users/{id:guid}/ai-context", async (Guid id, CoreService s, CancellationToken ct) =>
            Results.Ok(await s.GetAiContextAsync(id, ct))).RequireInternalKey();

        return app;
    }
}
