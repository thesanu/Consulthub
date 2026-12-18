using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ConsultHub.Logic.Security;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ConsultHub.Notifications.Services;

public sealed class EmailOptions { public string ApiKey { get; set; } = ""; public string From { get; set; } = "ConsultHub <onboarding@resend.dev>"; }
public sealed class Msg91Options { public string AuthKey { get; set; } = ""; public string FlowTemplateId { get; set; } = ""; }
public sealed class TwilioOptions { public string AccountSid { get; set; } = ""; public string AuthToken { get; set; } = ""; public string From { get; set; } = ""; }
public sealed class FirebaseOptions { public string ProjectId { get; set; } = ""; public string ClientEmail { get; set; } = ""; public string PrivateKey { get; set; } = ""; }
public sealed class WhatsAppOptions { public string AccessToken { get; set; } = ""; public string PhoneNumberId { get; set; } = ""; public string TemplateName { get; set; } = "consulthub_update"; public string Language { get; set; } = "en"; }

public sealed record Recipient(Guid UserId, string Email, string Name, string? Phone, IReadOnlyList<string> DeviceTokens);
public sealed record ChannelMessage(Recipient To, string Kind, string Title, string Text, string? SmsText, string? Link);
public sealed record ChannelResult(bool Sent, string Provider, string? Error = null, IReadOnlyList<string>? DeadTokens = null);

public interface INotificationChannel
{
    string Name { get; }
    bool Available { get; }
    Task<ChannelResult> SendAsync(ChannelMessage message, CancellationToken ct);
}

// ---------------------------------------------------------------- email (Resend)
public sealed class EmailChannel(HttpClient http, IOptions<EmailOptions> options) : INotificationChannel
{
    public string Name => "email";
    public bool Available => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public async Task<ChannelResult> SendAsync(ChannelMessage m, CancellationToken ct)
    {
        var html = $"""
            <div style="font-family:Arial,sans-serif;max-width:520px;margin:auto;color:#14213d">
              <h2 style="margin:0 0 12px">{WebUtility.HtmlEncode(m.Title)}</h2>
              <p style="line-height:1.55">Hi {WebUtility.HtmlEncode(m.To.Name)},</p>
              <p style="line-height:1.55">{WebUtility.HtmlEncode(m.Text)}</p>
              <p style="color:#5b6580;font-size:12px;margin-top:24px">ConsultHub, a product of Seema IT Solutions.</p>
            </div>
            """;
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent.Create(new { from = options.Value.From, to = new[] { m.To.Email }, subject = m.Title, html, text = $"Hi {m.To.Name},\n\n{m.Text}" })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ApiKey);
        using var response = await http.SendAsync(request, ct);
        return response.IsSuccessStatusCode ? new ChannelResult(true, "resend") : new ChannelResult(false, "resend", $"HTTP {(int)response.StatusCode}");
    }
}

// ---------------------------------------------------------------- SMS (MSG91 flow, or Twilio)
public sealed class SmsChannel(HttpClient http, IOptions<Msg91Options> msg91, IOptions<TwilioOptions> twilio) : INotificationChannel
{
    public string Name => "sms";
    private bool UseMsg91 => !string.IsNullOrWhiteSpace(msg91.Value.AuthKey) && !string.IsNullOrWhiteSpace(msg91.Value.FlowTemplateId);
    private bool UseTwilio => !string.IsNullOrWhiteSpace(twilio.Value.AccountSid) && !string.IsNullOrWhiteSpace(twilio.Value.AuthToken) && !string.IsNullOrWhiteSpace(twilio.Value.From);
    public bool Available => UseMsg91 || UseTwilio;

    public async Task<ChannelResult> SendAsync(ChannelMessage m, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(m.To.Phone) || string.IsNullOrWhiteSpace(m.SmsText)) return new ChannelResult(false, "sms", "no phone or text");

        if (UseMsg91)
        {
            // DLT-approved template with two variables: ##var1## = title, ##var2## = short text.
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://control.msg91.com/api/v5/flow/")
            {
                Content = JsonContent.Create(new
                {
                    template_id = msg91.Value.FlowTemplateId,
                    short_url = "0",
                    recipients = new[] { new Dictionary<string, string> { ["mobiles"] = PhoneNumbers.ForMsg91(m.To.Phone), ["var1"] = m.Title, ["var2"] = m.SmsText } }
                })
            };
            request.Headers.Add("authkey", msg91.Value.AuthKey);
            using var response = await http.SendAsync(request, ct);
            return response.IsSuccessStatusCode ? new ChannelResult(true, "msg91") : new ChannelResult(false, "msg91", $"HTTP {(int)response.StatusCode}");
        }

        var o = twilio.Value;
        using var tw = new HttpRequestMessage(HttpMethod.Post, $"https://api.twilio.com/2010-04-01/Accounts/{Uri.EscapeDataString(o.AccountSid)}/Messages.json")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["To"] = m.To.Phone, ["From"] = o.From, ["Body"] = $"{m.Title}: {m.SmsText}" })
        };
        tw.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{o.AccountSid}:{o.AuthToken}")));
        using var twResponse = await http.SendAsync(tw, ct);
        return twResponse.IsSuccessStatusCode ? new ChannelResult(true, "twilio") : new ChannelResult(false, "twilio", $"HTTP {(int)twResponse.StatusCode}");
    }
}

// ---------------------------------------------------------------- push (Firebase Cloud Messaging HTTP v1)
public sealed class PushChannel(HttpClient http, IMemoryCache cache, IOptions<FirebaseOptions> options, ILogger<PushChannel> logger) : INotificationChannel
{
    private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";
    public string Name => "push";
    public bool Available => !string.IsNullOrWhiteSpace(options.Value.ProjectId) && !string.IsNullOrWhiteSpace(options.Value.ClientEmail) && !string.IsNullOrWhiteSpace(options.Value.PrivateKey);

    private async Task<string> AccessTokenAsync(CancellationToken ct)
    {
        if (cache.TryGetValue("fcm:token", out string? cached) && cached is not null) return cached;

        var o = options.Value;
        using var rsa = RSA.Create();
        rsa.ImportFromPem(o.PrivateKey.Replace("\\n", "\n")); // the key is stored in one line with literal \n
        var now = DateTime.UtcNow;
        var assertion = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = o.ClientEmail,
            Audience = "https://oauth2.googleapis.com/token",
            IssuedAt = now,
            Expires = now.AddMinutes(55),
            Claims = new Dictionary<string, object> { ["scope"] = Scope },
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa) { CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
        });

        using var response = await http.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
            ["assertion"] = assertion
        }), ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var token = doc.RootElement.GetProperty("access_token").GetString()!;
        var seconds = doc.RootElement.TryGetProperty("expires_in", out var e) ? e.GetInt32() : 3600;
        cache.Set("fcm:token", token, TimeSpan.FromSeconds(Math.Max(60, seconds - 120)));
        return token;
    }

    public async Task<ChannelResult> SendAsync(ChannelMessage m, CancellationToken ct)
    {
        if (m.To.DeviceTokens.Count == 0) return new ChannelResult(false, "fcm", "no registered devices");
        string accessToken;
        try { accessToken = await AccessTokenAsync(ct); }
        catch (Exception ex) when (ex is HttpRequestException or CryptographicException or JsonException or FormatException)
        {
            logger.LogError(ex, "Could not get a Firebase access token.");
            return new ChannelResult(false, "fcm", "auth failed");
        }

        var dead = new List<string>();
        var sent = 0;
        foreach (var token in m.To.DeviceTokens)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(options.Value.ProjectId)}/messages:send")
            {
                Content = JsonContent.Create(new
                {
                    message = new
                    {
                        token,
                        notification = new { title = m.Title, body = m.Text.Length > 200 ? m.Text[..200] + "..." : m.Text },
                        data = new Dictionary<string, string> { ["kind"] = m.Kind, ["link"] = m.Link ?? "" }
                    }
                })
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode) sent++;
            else if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest) dead.Add(token); // unregistered or invalid token
        }
        return new ChannelResult(sent > 0, "fcm", sent > 0 ? null : "no device accepted the message", dead);
    }
}

// ---------------------------------------------------------------- WhatsApp Cloud API (template messages)
public sealed class WhatsAppChannel(HttpClient http, IOptions<WhatsAppOptions> options) : INotificationChannel
{
    public string Name => "whatsapp";
    public bool Available => !string.IsNullOrWhiteSpace(options.Value.AccessToken) && !string.IsNullOrWhiteSpace(options.Value.PhoneNumberId);

    public async Task<ChannelResult> SendAsync(ChannelMessage m, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(m.To.Phone) || string.IsNullOrWhiteSpace(m.SmsText)) return new ChannelResult(false, "whatsapp", "no phone or text");
        var o = options.Value;
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://graph.facebook.com/v20.0/{Uri.EscapeDataString(o.PhoneNumberId)}/messages")
        {
            Content = JsonContent.Create(new
            {
                messaging_product = "whatsapp",
                to = PhoneNumbers.ForMsg91(m.To.Phone),
                type = "template",
                template = new
                {
                    name = o.TemplateName,
                    language = new { code = o.Language },
                    components = new[] { new { type = "body", parameters = new[] { new { type = "text", text = m.Title }, new { type = "text", text = m.SmsText } } } }
                }
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.AccessToken);
        using var response = await http.SendAsync(request, ct);
        return response.IsSuccessStatusCode ? new ChannelResult(true, "whatsapp") : new ChannelResult(false, "whatsapp", $"HTTP {(int)response.StatusCode}");
    }
}
