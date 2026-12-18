using ConsultHub.Shared.Auth;

namespace ConsultHub.Identity.Domain;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    /// <summary>Null for accounts that only ever signed in with Google.</summary>
    public string? PasswordHash { get; set; }
    public string Role { get; set; } = Roles.Individual;
    public DateTime? EmailVerifiedAt { get; set; }
    public string? GoogleSubject { get; set; }
    public string? AppleSubject { get; set; }
    public string? FacebookSubject { get; set; }
    /// <summary>E.164, set only after the number was verified with an OTP.</summary>
    public string? PhoneNumber { get; set; }
    public DateTime? PhoneVerifiedAt { get; set; }
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntil { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public bool IsEmailVerified => EmailVerifiedAt.HasValue;
}

/// <summary>Throttle record for SMS OTPs (cost and abuse control). The OTP itself is generated and checked by the SMS provider.</summary>
public class PhoneChallenge
{
    public string Phone { get; set; } = string.Empty;
    public DateTime LastSentAt { get; set; }
    public DateTime WindowStartedAt { get; set; }
    public int SendsInWindow { get; set; }
}
