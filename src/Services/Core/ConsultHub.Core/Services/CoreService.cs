using System.Net.Mail;
using ConsultHub.Core.Data;
using ConsultHub.Core.Domain;
using ConsultHub.Shared.Auth;
using ConsultHub.Shared.Errors;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Core.Services;

public sealed record ProfileDto(
    string? AgeGroup, string? Stage, string? EducationLevel, string? Institution, string? FieldOfStudy,
    string? Occupation, int? YearsExperience, string? City, string? Goals, string? Interests);

public sealed record ConsentDto(string Type, bool Granted, string Version, bool Current);
public sealed record ConsentRequest(string? Type, bool Granted);
public sealed record AiContextDto(string? AgeGroup, bool AiProcessingConsent);
public sealed record OrganizationDto(Guid Id, string Name, string Type, string MyRole, DateTime CreatedAt);
public sealed record CreateOrganizationRequest(string? Name, string? Type);
public sealed record AddMemberRequest(string? Email, string? Role);
public sealed record MemberDto(Guid Id, string Email, string Role, string Status);
public sealed record FeedbackRequest(string? Type, string? Message);
public sealed record FeedbackDto(Guid Id, string? Email, string Type, string Message, string Status, DateTime CreatedAt);

public sealed class CoreService(CoreDbContext db, TimeProvider clock)
{
    private static readonly string[] AgeGroups = ["under_18", "18_24", "25_34", "35_plus"];
    private static readonly string[] OrgTypes = ["college", "school", "company", "other"];
    private static readonly string[] FeedbackTypes = ["bug", "idea", "praise", "other"];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------------------------------------------------------------- profile
    public async Task<ProfileDto> GetProfileAsync(Guid userId, CancellationToken ct)
    {
        var p = await db.Profiles.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, ct);
        return p is null ? new ProfileDto(null, null, null, null, null, null, null, null, null, null) : ToDto(p);
    }

    public async Task<ProfileDto> SaveProfileAsync(Guid userId, ProfileDto input, CancellationToken ct)
    {
        if (input.AgeGroup is not null && !AgeGroups.Contains(input.AgeGroup))
            throw AppException.BadRequest("validation_failed", "Choose a valid age group.");
        if (input.YearsExperience is < 0 or > 60)
            throw AppException.BadRequest("validation_failed", "Years of experience must be between 0 and 60.");

        var p = await db.Profiles.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null) { p = new Profile { UserId = userId }; db.Profiles.Add(p); }

        p.AgeGroup = Clean(input.AgeGroup, 16);
        p.Stage = Clean(input.Stage, 40);
        p.EducationLevel = Clean(input.EducationLevel, 80);
        p.Institution = Clean(input.Institution, 120);
        p.FieldOfStudy = Clean(input.FieldOfStudy, 120);
        p.Occupation = Clean(input.Occupation, 120);
        p.YearsExperience = input.YearsExperience;
        p.City = Clean(input.City, 80);
        p.Goals = Clean(input.Goals, 1000);
        p.Interests = Clean(input.Interests, 500);
        p.UpdatedAt = Now;
        await db.SaveChangesAsync(ct);
        return ToDto(p);
    }

    private static ProfileDto ToDto(Profile p) => new(p.AgeGroup, p.Stage, p.EducationLevel, p.Institution, p.FieldOfStudy,
        p.Occupation, p.YearsExperience, p.City, p.Goals, p.Interests);

    private static string? Clean(string? value, int max)
    {
        var v = value?.Trim();
        if (string.IsNullOrEmpty(v)) return null;
        return v.Length > max ? throw AppException.BadRequest("validation_failed", $"A field is too long (max {max} characters).") : v;
    }

    // ---------------------------------------------------------------- consent
    public async Task<IReadOnlyList<ConsentDto>> GetConsentsAsync(Guid userId, CancellationToken ct)
    {
        var rows = await db.Consents.AsNoTracking().Where(c => c.UserId == userId).ToListAsync(ct);
        return ConsentTypes.All.Select(type =>
        {
            var row = rows.FirstOrDefault(r => r.Type == type);
            return new ConsentDto(type, row?.Granted ?? false, row?.Version ?? "", row?.Version == ConsentTypes.CurrentVersion);
        }).ToList();
    }

    public async Task SetConsentAsync(Guid userId, ConsentRequest request, CancellationToken ct)
    {
        var type = request.Type?.Trim().ToLowerInvariant() ?? "";
        if (!ConsentTypes.All.Contains(type))
            throw AppException.BadRequest("validation_failed", "Unknown consent type.");

        var row = await db.Consents.SingleOrDefaultAsync(c => c.UserId == userId && c.Type == type, ct);
        if (row is null) { row = new Consent { UserId = userId, Type = type }; db.Consents.Add(row); }
        row.Granted = request.Granted;
        row.Version = ConsentTypes.CurrentVersion;
        row.UpdatedAt = Now;
        db.ConsentEvents.Add(new ConsentEvent { UserId = userId, Type = type, Version = row.Version, Granted = request.Granted, At = Now });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Used by the AI service before every chat: age group for safer guidance, and whether AI processing was agreed to.</summary>
    public async Task<AiContextDto> GetAiContextAsync(Guid userId, CancellationToken ct)
    {
        var age = await db.Profiles.AsNoTracking().Where(p => p.UserId == userId).Select(p => p.AgeGroup).SingleOrDefaultAsync(ct);
        var consent = await db.Consents.AsNoTracking().AnyAsync(c =>
            c.UserId == userId && c.Type == ConsentTypes.AiProcessing && c.Granted && c.Version == ConsentTypes.CurrentVersion, ct);
        return new AiContextDto(age, consent);
    }

    // ---------------------------------------------------------------- organizations
    public async Task<OrganizationDto> CreateOrganizationAsync(Guid userId, string role, CreateOrganizationRequest request, CancellationToken ct)
    {
        if (role is not (Roles.CollegeAdmin or Roles.OrganizationAdmin or Roles.SuperAdmin))
            throw AppException.Forbidden("forbidden", "Only institution or organization administrators can create organizations.");

        var name = request.Name?.Trim() ?? "";
        var type = request.Type?.Trim().ToLowerInvariant() ?? "other";
        if (name.Length is < 2 or > 120) throw AppException.BadRequest("validation_failed", "Enter an organization name (2-120 characters).");
        if (!OrgTypes.Contains(type)) throw AppException.BadRequest("validation_failed", "Choose a valid organization type.");

        var org = new Organization { Name = name, Type = type, OwnerUserId = userId, CreatedAt = Now };
        db.Organizations.Add(org);
        db.OrganizationMembers.Add(new OrganizationMember
        {
            OrganizationId = org.Id, Email = "", UserId = userId, Role = "admin", Status = "active", CreatedAt = Now
        });
        await db.SaveChangesAsync(ct);
        return new OrganizationDto(org.Id, org.Name, org.Type, "admin", org.CreatedAt);
    }

    public async Task<IReadOnlyList<OrganizationDto>> ListMyOrganizationsAsync(Guid userId, string email, CancellationToken ct)
    {
        var normalized = email.Trim().ToLowerInvariant();

        // Accept pending invitations addressed to this (verified) email.
        var pending = await db.OrganizationMembers.Where(m => m.Email == normalized && m.UserId == null).ToListAsync(ct);
        foreach (var invite in pending) { invite.UserId = userId; invite.Status = "active"; }
        if (pending.Count > 0) await db.SaveChangesAsync(ct);

        return await (from m in db.OrganizationMembers.AsNoTracking()
                      join o in db.Organizations.AsNoTracking() on m.OrganizationId equals o.Id
                      where m.UserId == userId
                      orderby o.Name
                      select new OrganizationDto(o.Id, o.Name, o.Type, m.Role, o.CreatedAt)).ToListAsync(ct);
    }

    public async Task<MemberDto> AddMemberAsync(Guid userId, Guid organizationId, AddMemberRequest request, CancellationToken ct)
    {
        await RequireOrgAdminAsync(userId, organizationId, ct);

        var email = request.Email?.Trim() ?? "";
        if (!MailAddress.TryCreate(email, out var parsed) || !string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase))
            throw AppException.BadRequest("validation_failed", "Enter a valid email address.");
        var role = request.Role?.Trim().ToLowerInvariant() is "admin" ? "admin" : "member";
        var normalized = email.ToLowerInvariant();

        if (await db.OrganizationMembers.AnyAsync(m => m.OrganizationId == organizationId && m.Email == normalized, ct))
            throw AppException.Conflict("already_member", "That person is already invited or a member.");

        var member = new OrganizationMember { OrganizationId = organizationId, Email = normalized, Role = role, Status = "invited", CreatedAt = Now };
        db.OrganizationMembers.Add(member);
        await db.SaveChangesAsync(ct);
        return new MemberDto(member.Id, member.Email, member.Role, member.Status);
    }

    public async Task<IReadOnlyList<MemberDto>> ListMembersAsync(Guid userId, Guid organizationId, CancellationToken ct)
    {
        await RequireOrgAdminAsync(userId, organizationId, ct);
        return await db.OrganizationMembers.AsNoTracking()
            .Where(m => m.OrganizationId == organizationId && m.Email != "")
            .OrderBy(m => m.Email)
            .Select(m => new MemberDto(m.Id, m.Email, m.Role, m.Status)).ToListAsync(ct);
    }

    private async Task RequireOrgAdminAsync(Guid userId, Guid organizationId, CancellationToken ct)
    {
        var isAdmin = await db.OrganizationMembers.AnyAsync(m =>
            m.OrganizationId == organizationId && m.UserId == userId && m.Role == "admin", ct);
        if (!isAdmin) throw AppException.NotFound("organization_not_found", "Organization not found.");
    }

    // ---------------------------------------------------------------- feedback
    public async Task SubmitFeedbackAsync(Guid userId, string? email, FeedbackRequest request, CancellationToken ct)
    {
        var message = request.Message?.Trim() ?? "";
        var type = request.Type?.Trim().ToLowerInvariant() ?? "other";
        if (message.Length is < 3 or > 2000) throw AppException.BadRequest("validation_failed", "Write 3-2000 characters of feedback.");
        if (!FeedbackTypes.Contains(type)) type = "other";

        db.Feedback.Add(new Feedback { UserId = userId, Email = email, Type = type, Message = message, CreatedAt = Now });
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<FeedbackDto>> ListFeedbackAsync(CancellationToken ct) =>
        await db.Feedback.AsNoTracking().OrderByDescending(f => f.CreatedAt).Take(200)
            .Select(f => new FeedbackDto(f.Id, f.Email, f.Type, f.Message, f.Status, f.CreatedAt)).ToListAsync(ct);

    public async Task SetFeedbackStatusAsync(Guid id, string? status, CancellationToken ct)
    {
        if (status is not ("new" or "seen" or "done")) throw AppException.BadRequest("validation_failed", "Invalid status.");
        var item = await db.Feedback.SingleOrDefaultAsync(f => f.Id == id, ct)
                   ?? throw AppException.NotFound("not_found", "Feedback not found.");
        item.Status = status;
        await db.SaveChangesAsync(ct);
    }
}
