using System.Net.Http.Headers;
using System.Text.Json;
using ConsultHub.Identity.Options;
using ConsultHub.Logic.Security;
using ConsultHub.Shared.Errors;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ConsultHub.Identity.Services;

public sealed record SocialIdentity(string Subject, string? Email, bool EmailVerified, string? Name);

// ------------------------------------------------------------------ Cloudflare Turnstile (bot protection)
public interface ITurnstileVerifier
{
    /// <summary>Throws a 400 when Turnstile is configured and the token is missing or invalid. No-op when not configured.</summary>
    Task VerifyAsync(string? token, string? remoteIp, CancellationToken ct);
}

public sealed class TurnstileVerifier(HttpClient http, IOptions<TurnstileOptions> options, ILogger<TurnstileVerifier> logger) : ITurnstileVerifier
{
    public async Task VerifyAsync(string? token, string? remoteIp, CancellationToken ct)
    {
        var secret = options.Value.SecretKey;
        if (string.IsNullOrWhiteSpace(secret)) return;
        if (string.IsNullOrWhiteSpace(token))
            throw AppException.BadRequest("captcha_failed", "Please complete the security check and try again.");

        try
        {
            var form = new Dictionary<string, string> { ["secret"] = secret, ["response"] = token };
            if (!string.IsNullOrWhiteSpace(remoteIp)) form["remoteip"] = remoteIp;
            using var response = await http.PostAsync("https://challenges.cloudflare.com/turnstile/v0/siteverify", new FormUrlEncodedContent(form), ct);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (doc.RootElement.TryGetProperty("success", out var ok) && ok.GetBoolean()) return;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogError(ex, "Turnstile verification could not be completed.");
            throw new AppException(503, "captcha_unavailable", "The security check is unavailable right now. Please try again shortly.");
        }
        throw AppException.BadRequest("captcha_failed", "Please complete the security check and try again.");
    }
}

// ------------------------------------------------------------------ Pwned Passwords (k-anonymity, no key)
public interface IPasswordBreachChecker
{
    Task<bool> IsBreachedAsync(string password, CancellationToken ct);
}

public sealed class PasswordBreachChecker(HttpClient http, ILogger<PasswordBreachChecker> logger) : IPasswordBreachChecker
{
    public async Task<bool> IsBreachedAsync(string password, CancellationToken ct)
    {
        try
        {
            var (prefix, suffix) = PwnedPasswords.HashParts(password);
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.pwnedpasswords.com/range/{prefix}");
            request.Headers.Add("Add-Padding", "true"); // hides how many real matches the range has
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return false;
            return PwnedPasswords.CountInRange(await response.Content.ReadAsStringAsync(ct), suffix) > 0;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Breached-password check skipped (service unreachable).");
            return false; // never block sign-up just because the check is down
        }
    }
}

// ------------------------------------------------------------------ SMS OTP (MSG91)
public interface IOtpSender
{
    Task SendAsync(string e164Phone, CancellationToken ct);
    Task<bool> VerifyAsync(string e164Phone, string otp, CancellationToken ct);
}

public sealed class Msg91OtpSender(HttpClient http, IOptions<Msg91Options> options, ILogger<Msg91OtpSender> logger) : IOtpSender
{
    private readonly Msg91Options _o = options.Value;

    public async Task SendAsync(string e164Phone, CancellationToken ct)
    {
        var url = $"https://control.msg91.com/api/v5/otp?template_id={Uri.EscapeDataString(_o.OtpTemplateId)}" +
                  $"&mobile={PhoneNumbers.ForMsg91(e164Phone)}&authkey={Uri.EscapeDataString(_o.AuthKey)}&otp_expiry={_o.OtpExpiryMinutes}";
        try
        {
            using var response = await http.PostAsync(url, new StringContent("{}", System.Text.Encoding.UTF8, "application/json"), ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode || !IsSuccess(body))
            {
                logger.LogError("MSG91 OTP send failed: {Status} {Body}", (int)response.StatusCode, body);
                throw new AppException(502, "sms_failed", "We could not send the SMS. Please try again.");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(ex, "MSG91 unreachable.");
            throw new AppException(502, "sms_failed", "We could not send the SMS. Please try again.");
        }
    }

    public async Task<bool> VerifyAsync(string e164Phone, string otp, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://control.msg91.com/api/v5/otp/verify?otp={Uri.EscapeDataString(otp)}&mobile={PhoneNumbers.ForMsg91(e164Phone)}");
        request.Headers.Add("authkey", _o.AuthKey);
        try
        {
            using var response = await http.SendAsync(request, ct);
            return IsSuccess(await response.Content.ReadAsStringAsync(ct));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(ex, "MSG91 unreachable during verification.");
            throw new AppException(502, "sms_failed", "We could not check the code. Please try again.");
        }
    }

    private static bool IsSuccess(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("type", out var t) && t.GetString() == "success";
        }
        catch (JsonException) { return false; }
    }
}

/// <summary>Development fallback when MSG91 is not configured: the code is logged instead of texted. Never use in production.</summary>
public sealed class DevOtpSender(IMemoryCache cache, ILogger<DevOtpSender> logger) : IOtpSender
{
    public Task SendAsync(string e164Phone, CancellationToken ct)
    {
        var code = Random.Shared.Next(100000, 999999).ToString();
        cache.Set("otp:" + e164Phone, code, TimeSpan.FromMinutes(10));
        logger.LogWarning("OTP (not sent, MSG91 is not configured) for {Phone}: {Code}", PhoneNumbers.Mask(e164Phone), code);
        return Task.CompletedTask;
    }

    public Task<bool> VerifyAsync(string e164Phone, string otp, CancellationToken ct) =>
        Task.FromResult(cache.TryGetValue("otp:" + e164Phone, out string? code) && code == otp);
}

// ------------------------------------------------------------------ Sign in with Apple
public interface IAppleTokenVerifier
{
    Task<SocialIdentity> VerifyAsync(string idToken, CancellationToken ct);
}

public sealed class AppleTokenVerifier(HttpClient http, IMemoryCache cache, IOptions<AppleOptions> options) : IAppleTokenVerifier
{
    private const string Issuer = "https://appleid.apple.com";

    public async Task<SocialIdentity> VerifyAsync(string idToken, CancellationToken ct)
    {
        var clientId = options.Value.ClientId;
        if (string.IsNullOrWhiteSpace(clientId))
            throw new AppException(501, "apple_not_configured", "Sign in with Apple is not configured on this server.");

        var keys = await cache.GetOrCreateAsync("apple:jwks", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(12);
            var json = await http.GetStringAsync($"{Issuer}/auth/keys", ct);
            return new JsonWebKeySet(json).GetSigningKeys().ToList();
        }) ?? [];

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuer = Issuer,
            ValidAudience = clientId,
            IssuerSigningKeys = keys,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256]
        });
        if (!result.IsValid)
            throw AppException.Unauthorized("invalid_apple_token", "Apple sign-in failed. Please try again.");

        var claims = result.Claims;
        var sub = claims.TryGetValue("sub", out var s) ? s?.ToString() : null;
        if (string.IsNullOrEmpty(sub))
            throw AppException.Unauthorized("invalid_apple_token", "Apple sign-in failed. Please try again.");

        var email = claims.TryGetValue("email", out var e) ? e?.ToString() : null;
        var verified = claims.TryGetValue("email_verified", out var v) && string.Equals(v?.ToString(), "true", StringComparison.OrdinalIgnoreCase);
        return new SocialIdentity(sub, email, verified, null);
    }
}

// ------------------------------------------------------------------ Facebook login
public interface IFacebookTokenVerifier
{
    Task<SocialIdentity> VerifyAsync(string accessToken, CancellationToken ct);
}

public sealed class FacebookTokenVerifier(HttpClient http, IOptions<FacebookOptions> options) : IFacebookTokenVerifier
{
    public async Task<SocialIdentity> VerifyAsync(string accessToken, CancellationToken ct)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.AppId) || string.IsNullOrWhiteSpace(o.AppSecret))
            throw new AppException(501, "facebook_not_configured", "Facebook login is not configured on this server.");

        try
        {
            // 1) the token must be valid and issued for OUR app (otherwise a token from any other app would be accepted)
            var debug = await http.GetStringAsync(
                $"https://graph.facebook.com/debug_token?input_token={Uri.EscapeDataString(accessToken)}&access_token={Uri.EscapeDataString(o.AppId + "|" + o.AppSecret)}", ct);
            using (var doc = JsonDocument.Parse(debug))
            {
                var data = doc.RootElement.GetProperty("data");
                if (!data.GetProperty("is_valid").GetBoolean() || data.GetProperty("app_id").GetString() != o.AppId)
                    throw AppException.Unauthorized("invalid_facebook_token", "Facebook sign-in failed. Please try again.");
            }

            // 2) read the profile
            var me = await http.GetStringAsync($"https://graph.facebook.com/v20.0/me?fields=id,name,email&access_token={Uri.EscapeDataString(accessToken)}", ct);
            using var profile = JsonDocument.Parse(me);
            var root = profile.RootElement;
            var id = root.GetProperty("id").GetString()!;
            var email = root.TryGetProperty("email", out var em) ? em.GetString() : null;
            var name = root.TryGetProperty("name", out var nm) ? nm.GetString() : null;
            return new SocialIdentity(id, email, false, name); // Facebook does not guarantee email ownership
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException)
        {
            throw AppException.Unauthorized("invalid_facebook_token", "Facebook sign-in failed. Please try again.");
        }
    }
}
