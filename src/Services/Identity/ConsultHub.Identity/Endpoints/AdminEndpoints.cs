using System.Security.Claims;
using ConsultHub.Identity.Data;
using ConsultHub.Shared.Auth;
using ConsultHub.Shared.Errors;
using ConsultHub.Shared.Security;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Identity.Endpoints;

public sealed record AdminUserDto(Guid Id, string Email, string FullName, string Role, bool EmailVerified, bool IsActive, DateTime CreatedAt, DateTime? LastLoginAt);
public sealed record AdminUserPage(int Total, int Page, int PageSize, IReadOnlyList<AdminUserDto> Items);
public sealed record UpdateUserRequest(bool? IsActive, string? Role);

public static class AdminEndpoints
{
    private const int PageSize = 25;

    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/admin").RequireAuthorization(JwtAuthExtensions.SuperAdminPolicy);

        admin.MapGet("/users", async (string? q, int? page, IdentityDbContext db, CancellationToken ct) =>
        {
            var query = db.Users.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim().ToLowerInvariant();
                query = query.Where(u => u.NormalizedEmail.Contains(term) || u.FullName.ToLower().Contains(term));
            }

            var current = Math.Max(1, page ?? 1);
            var total = await query.CountAsync(ct);
            var items = await query.OrderByDescending(u => u.CreatedAt).Skip((current - 1) * PageSize).Take(PageSize)
                .Select(u => new AdminUserDto(u.Id, u.Email, u.FullName, u.Role, u.EmailVerifiedAt != null, u.IsActive, u.CreatedAt, u.LastLoginAt))
                .ToListAsync(ct);
            return Results.Ok(new AdminUserPage(total, current, PageSize, items));
        });

        admin.MapPatch("/users/{id:guid}", async (Guid id, UpdateUserRequest body, ClaimsPrincipal caller, IdentityDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct)
                       ?? throw AppException.NotFound("user_not_found", "User not found.");
            var isSelf = caller.GetUserId() == id;

            if (body.Role is not null)
            {
                var role = body.Role.Trim().ToLowerInvariant();
                if (!Roles.All.Contains(role)) throw AppException.BadRequest("validation_failed", "Unknown role.");
                if (isSelf && role != Roles.SuperAdmin) throw AppException.BadRequest("validation_failed", "You cannot remove your own admin role.");
                user.Role = role;
            }

            if (body.IsActive is { } active)
            {
                if (isSelf && !active) throw AppException.BadRequest("validation_failed", "You cannot disable your own account.");
                user.IsActive = active;
                if (!active)
                {
                    var now = clock.GetUtcNow().UtcDateTime;
                    var sessions = await db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null).ToListAsync(ct);
                    foreach (var session in sessions) session.RevokedAt = now;
                }
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }
}
