using System.Net.Mail;
using ConsultHub.Shared.Auth;
using ConsultHub.Shared.Errors;

namespace ConsultHub.Identity.Services;

/// <summary>Input rules. Each method returns the cleaned value or throws a 400 <see cref="AppException"/>.</summary>
public static class Validation
{
    public const int MinPasswordLength = 10;
    public const int MaxPasswordLength = 128;

    public static string Email(string? value)
    {
        var email = value?.Trim() ?? string.Empty;
        if (email.Length is 0 or > 320
            || !MailAddress.TryCreate(email, out var parsed)
            || !string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase)
            || !parsed.Host.Contains('.'))
        {
            throw AppException.BadRequest("validation_failed", "Enter a valid email address.");
        }
        return email;
    }

    public static string Password(string? value)
    {
        var password = value ?? string.Empty;
        if (password.Length < MinPasswordLength || password.Length > MaxPasswordLength
            || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
        {
            throw AppException.BadRequest("validation_failed",
                $"Password must be {MinPasswordLength}-{MaxPasswordLength} characters and include at least one letter and one number.");
        }
        return password;
    }

    public static string FullName(string? value)
    {
        var name = value?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 100)
            throw AppException.BadRequest("validation_failed", "Enter your full name (2-100 characters).");
        return name;
    }

    /// <summary>Only non-privileged roles can be chosen at sign-up; default is individual.</summary>
    public static string SignUpRole(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Roles.Individual;
        var role = value.Trim().ToLowerInvariant();
        if (!Roles.SelfServiceSignUp.Contains(role))
            throw AppException.BadRequest("validation_failed", "That role cannot be selected at sign-up.");
        return role;
    }
}
