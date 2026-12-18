namespace ConsultHub.Core.Domain;

public class Profile
{
    public Guid UserId { get; set; }
    /// <summary>under_18, 18_24, 25_34, 35_plus. Used to keep AI guidance age-appropriate.</summary>
    public string? AgeGroup { get; set; }
    public string? Stage { get; set; }
    public string? EducationLevel { get; set; }
    public string? Institution { get; set; }
    public string? FieldOfStudy { get; set; }
    public string? Occupation { get; set; }
    public int? YearsExperience { get; set; }
    public string? City { get; set; }
    public string? Goals { get; set; }
    public string? Interests { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public static class ConsentTypes
{
    public const string Terms = "terms";
    public const string Privacy = "privacy";
    public const string AiProcessing = "ai_processing";
    public const string Marketing = "marketing";
    public static readonly string[] All = [Terms, Privacy, AiProcessing, Marketing];
    public static readonly string[] Required = [Terms, Privacy, AiProcessing];
    /// <summary>Bump when the legal text changes so users are asked again.</summary>
    public const string CurrentVersion = "2026-12";
}

/// <summary>Current consent state, one row per user and type.</summary>
public class Consent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public bool Granted { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Append-only history of every consent decision (audit trail).</summary>
public class ConsentEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public bool Granted { get; set; }
    public DateTime At { get; set; }
}

public class Organization
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = "college"; // college | school | company | other
    public Guid OwnerUserId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class OrganizationMember
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public string Email { get; set; } = string.Empty; // normalised
    public Guid? UserId { get; set; }
    public string Role { get; set; } = "member"; // admin | member
    public string Status { get; set; } = "invited"; // invited | active
    public DateTime CreatedAt { get; set; }
}

public class Feedback
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string? Email { get; set; }
    public string Type { get; set; } = "other"; // bug | idea | praise | other
    public string Message { get; set; } = string.Empty;
    public string Status { get; set; } = "new"; // new | seen | done
    public DateTime CreatedAt { get; set; }
}
