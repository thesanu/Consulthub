namespace ConsultHub.Shared.Security;

/// <summary>Bound from the "Jwt" configuration section. SigningKey comes from the Jwt__SigningKey environment variable.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "consulthub";
    public string Audience { get; set; } = "consulthub-api";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}
