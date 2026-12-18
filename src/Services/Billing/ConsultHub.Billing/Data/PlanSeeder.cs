using ConsultHub.Billing.Domain;
using ConsultHub.Logic.Billing;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Billing.Data;

public static class PlanSeeder
{
    /// <summary>Starting plans. Prices and limits are placeholders: edit them in the admin portal (or the plans table) before launch.</summary>
    public static async Task SeedAsync(BillingDbContext db, CancellationToken ct = default)
    {
        if (await db.Plans.AnyAsync(ct)) return;

        var all = new[] { "career", "student", "job_switch" };
        db.Plans.AddRange(
            new Plan
            {
                Id = "free", Name = "Free", Description = "Try the Career Guide with a small daily allowance.",
                PricePaise = 0, DurationDays = 36500, SortOrder = 0,
                EntitlementsJson = PlanEntitlements.Free.ToJson()
            },
            new Plan
            {
                Id = "plus", Name = "Plus", Description = "All consultants, more daily messages and monthly roadmap reports.",
                PricePaise = 19900, DurationDays = 30, SortOrder = 1,
                EntitlementsJson = new PlanEntitlements(100, 3, all, "claude-haiku-5-5", "claude-sonnet-5-5", 900, 16, WebResearch: true, Voice: false).ToJson()
            },
            new Plan
            {
                Id = "pro", Name = "Pro", Description = "Highest limits and the most reports, for serious planning.",
                PricePaise = 49900, DurationDays = 30, SortOrder = 2,
                EntitlementsJson = new PlanEntitlements(300, 12, all, "claude-haiku-5-5", "claude-sonnet-5-5", 1200, 24, WebResearch: true, Voice: true).ToJson()
            });
        await db.SaveChangesAsync(ct);
    }
}
