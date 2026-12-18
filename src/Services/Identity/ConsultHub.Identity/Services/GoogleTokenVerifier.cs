using ConsultHub.Identity.Options;
using ConsultHub.Shared.Errors;
using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace ConsultHub.Identity.Services;

public sealed record GoogleIdentity(string Subject, string Email, bool EmailVerified, string? Name);

public interface IGoogleTokenVerifier
{
    Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken ct);
}

/// <summary>Validates a Google ID token (signature, expiry, audience = our client id) using Google's official library.</summary>
public sealed class GoogleTokenVerifier(IOptions<GoogleOptions> options) : IGoogleTokenVerifier
{
    public async Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken ct)
    {
        var clientId = options.Value.ClientId;
        if (string.IsNullOrWhiteSpace(clientId))
            throw new AppException(StatusCodes.Status501NotImplemented, "google_not_configured", "Google sign-in is not configured on this server.");

        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = [clientId] });
            return new GoogleIdentity(payload.Subject, payload.Email, payload.EmailVerified, payload.Name);
        }
        catch (InvalidJwtException)
        {
            throw AppException.Unauthorized("invalid_google_token", "Google sign-in failed. Please try again.");
        }
    }
}
