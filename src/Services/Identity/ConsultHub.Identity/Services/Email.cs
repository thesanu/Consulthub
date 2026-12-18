using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ConsultHub.Identity.Options;
using Microsoft.Extensions.Options;

namespace ConsultHub.Identity.Services;

public sealed record EmailMessage(string To, string Subject, string TextBody, string HtmlBody);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

/// <summary>Development sender: writes the email (including links) to the log. Used when no Email:ApiKey is set.</summary>
public sealed class LogEmailSender(ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        logger.LogWarning("EMAIL (not sent, no provider configured) to {To} | {Subject} | {Body}",
            message.To, message.Subject, message.TextBody);
        return Task.CompletedTask;
    }
}

/// <summary>Sends through the Resend REST API (https://resend.com). No SDK needed.</summary>
public sealed class ResendEmailSender(HttpClient http, IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var opts = options.Value;
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent.Create(new
            {
                from = opts.From,
                to = new[] { message.To },
                subject = message.Subject,
                html = message.HtmlBody,
                text = message.TextBody
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opts.ApiKey);

        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }
}

public static class EmailTemplates
{
    public static EmailMessage Verification(string to, string name, string link, int hours) => Build(
        to, "Verify your email address", name,
        "Please confirm your email address to activate your account.",
        "Verify email", link, $"This link expires in {hours} hours. If you did not create an account, you can ignore this email.");

    public static EmailMessage PasswordReset(string to, string name, string link, int minutes) => Build(
        to, "Reset your password", name,
        "We received a request to reset your password.",
        "Reset password", link, $"This link expires in {minutes} minutes. If you did not ask for this, you can ignore this email.");

    private static EmailMessage Build(string to, string subject, string name, string intro, string button, string link, string footer)
    {
        var text = $"Hi {name},\n\n{intro}\n\n{button}: {link}\n\n{footer}";
        var html = $"""
            <div style="font-family:Arial,sans-serif;max-width:480px;margin:auto">
              <p>Hi {WebUtility.HtmlEncode(name)},</p>
              <p>{WebUtility.HtmlEncode(intro)}</p>
              <p><a href="{WebUtility.HtmlEncode(link)}" style="background:#1d4ed8;color:#fff;padding:10px 18px;border-radius:6px;text-decoration:none">{WebUtility.HtmlEncode(button)}</a></p>
              <p style="color:#555;font-size:13px">{WebUtility.HtmlEncode(footer)}</p>
            </div>
            """;
        return new EmailMessage(to, subject, text, html);
    }
}
