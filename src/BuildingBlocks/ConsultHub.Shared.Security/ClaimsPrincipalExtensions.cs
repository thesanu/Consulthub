using System.Security.Claims;

namespace ConsultHub.Shared.Security;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirst("sub")?.Value, out var id) ? id : null;

    public static string? GetRole(this ClaimsPrincipal principal) => principal.FindFirst("role")?.Value;
}
