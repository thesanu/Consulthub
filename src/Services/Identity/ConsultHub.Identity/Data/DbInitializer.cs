using ConsultHub.Identity.Domain;
using ConsultHub.Identity.Options;
using ConsultHub.Identity.Services;
using ConsultHub.Shared.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ConsultHub.Identity.Data;

public static class DbInitializer
{
    /// <summary>
    /// Database:Mode = Migrate (default) or None. Schema changes are managed by EF Core migrations.
    /// Then optionally seeds the first super admin from Seed:AdminEmail / Seed:AdminPassword.
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<IdentityDbContext>();
        var logger = sp.GetRequiredService<ILogger<IdentityDbContext>>();
        var mode = sp.GetRequiredService<IConfiguration>()["Database:Mode"] ?? "Migrate";

        switch (mode)
        {
            case "Migrate": await db.Database.MigrateAsync(ct); break;
            case "None": logger.LogInformation("Database initialisation skipped (Database:Mode=None)."); break;
            default: throw new InvalidOperationException($"Unsupported Database:Mode '{mode}'. Use Migrate or None.");
        }

        var seed = sp.GetRequiredService<IOptions<SeedOptions>>().Value;
        if (string.IsNullOrWhiteSpace(seed.AdminEmail) || string.IsNullOrWhiteSpace(seed.AdminPassword)) return;

        var email = Validation.Email(seed.AdminEmail);
        Validation.Password(seed.AdminPassword);
        var normalized = AuthService.Normalize(email);
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct)) return;

        var clock = sp.GetRequiredService<TimeProvider>();
        var hasher = sp.GetRequiredService<IPasswordHasher<User>>();
        var admin = new User
        {
            Email = email,
            NormalizedEmail = normalized,
            FullName = string.IsNullOrWhiteSpace(seed.AdminName) ? "Platform Admin" : seed.AdminName.Trim(),
            Role = Roles.SuperAdmin,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
            EmailVerifiedAt = clock.GetUtcNow().UtcDateTime
        };
        admin.PasswordHash = hasher.HashPassword(admin, seed.AdminPassword);
        db.Users.Add(admin);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded super admin {Email}.", email);
    }
}
