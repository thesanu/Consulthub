using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using ConsultHub.Identity.Data;
using ConsultHub.Identity.Services;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Errors;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ConsultHub.Identity.Tests;

public sealed class CapturingEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        Sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public int CountTo(string address) => Sent.Count(m => m.To.Equals(address, StringComparison.OrdinalIgnoreCase));

    /// <summary>Extracts the one-time token from the most recent email sent to the address.</summary>
    public string LastToken(string address)
    {
        var message = Sent.Last(m => m.To.Equals(address, StringComparison.OrdinalIgnoreCase));
        var match = Regex.Match(message.TextBody, @"token=([A-Za-z0-9_-]+)");
        Assert.True(match.Success, "No token found in the email body.");
        return match.Groups[1].Value;
    }
}

public sealed class FakeGoogleVerifier : IGoogleTokenVerifier
{
    public Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken ct) =>
        idToken == "good-google-token"
            ? Task.FromResult(new GoogleIdentity("google-sub-123", "gina@example.com", true, "Gina Google"))
            : throw AppException.Unauthorized("invalid_google_token", "Google sign-in failed.");
}

public sealed class FakeBreachChecker : IPasswordBreachChecker
{
    public Task<bool> IsBreachedAsync(string password, CancellationToken ct) => Task.FromResult(password.StartsWith("Breached"));
}

public sealed class FakeOtpSender : IOtpSender
{
    public const string Code = "123456";
    public ConcurrentQueue<string> Sent { get; } = new();
    public Task SendAsync(string e164Phone, CancellationToken ct) { Sent.Enqueue(e164Phone); return Task.CompletedTask; }
    public Task<bool> VerifyAsync(string e164Phone, string otp, CancellationToken ct) => Task.FromResult(otp == Code);
}

/// <summary>Token format for tests: "apple:SUBJECT:email:true|false".</summary>
public sealed class FakeAppleVerifier : IAppleTokenVerifier
{
    public Task<SocialIdentity> VerifyAsync(string idToken, CancellationToken ct)
    {
        var p = idToken.Split(':');
        if (p.Length != 4 || p[0] != "apple") throw AppException.Unauthorized("invalid_apple_token", "bad");
        return Task.FromResult(new SocialIdentity(p[1], p[2], p[3] == "true", null));
    }
}

/// <summary>Token format for tests: "fb:SUBJECT:email".</summary>
public sealed class FakeFacebookVerifier : IFacebookTokenVerifier
{
    public Task<SocialIdentity> VerifyAsync(string accessToken, CancellationToken ct)
    {
        var p = accessToken.Split(':');
        if (p.Length != 3 || p[0] != "fb") throw AppException.Unauthorized("invalid_facebook_token", "bad");
        return Task.FromResult(new SocialIdentity(p[1], p[2], false, "Fb User"));
    }
}

public sealed class RecordingHandler : HttpMessageHandler
{
    public ConcurrentQueue<string> Bodies { get; } = new();
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Bodies.Enqueue(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
        return new HttpResponseMessage(System.Net.HttpStatusCode.Accepted);
    }
}

public sealed class FailingTurnstile : ITurnstileVerifier
{
    public Task VerifyAsync(string? token, string? remoteIp, CancellationToken ct) =>
        token == "ok-token" ? Task.CompletedTask : throw AppException.BadRequest("captcha_failed", "Please complete the security check.");
}

/// <summary>Same service, but with the bot check switched on.</summary>
public sealed class CaptchaFactory : IdentityFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ITurnstileVerifier>();
            services.AddSingleton<ITurnstileVerifier, FailingTurnstile>();
        });
    }
}

/// <summary>Boots the real Identity service in-process with an in-memory database and captured emails.</summary>
public class IdentityFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@example.com";
    public const string AdminPassword = "AdminPassw0rd!";
    public const string InternalKey = "test-internal-key-0123456789-abcdef";

    private readonly string _dbName = Guid.NewGuid().ToString();
    public CapturingEmailSender Emails { get; } = new();
    public FakeOtpSender Otp { get; } = new();
    public RecordingHandler Notifications { get; } = new();

    static IdentityFactory()
    {
        // Environment variables are visible to Program.cs's startup code, unlike late test configuration.
        Environment.SetEnvironmentVariable("Jwt__SigningKey", "test-signing-key-at-least-32-characters-long!!");
        Environment.SetEnvironmentVariable("App__ReuseGraceSeconds", "0"); // make reuse detection immediate in tests
        Environment.SetEnvironmentVariable("Database__Mode", "None"); // the in-memory test database has no migrations
        Environment.SetEnvironmentVariable("Internal__ApiKey", InternalKey);
        Environment.SetEnvironmentVariable("Seed__AdminEmail", AdminEmail);
        Environment.SetEnvironmentVariable("Seed__AdminPassword", AdminPassword);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<IdentityDbContext>>();
            services.AddDbContext<IdentityDbContext>(o => o.UseInMemoryDatabase(_dbName));

            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);

            services.RemoveAll<IGoogleTokenVerifier>();
            services.AddSingleton<IGoogleTokenVerifier, FakeGoogleVerifier>();

            services.RemoveAll<IPasswordBreachChecker>();
            services.AddSingleton<IPasswordBreachChecker, FakeBreachChecker>();
            services.RemoveAll<IOtpSender>();
            services.AddSingleton<IOtpSender>(Otp);
            services.RemoveAll<IAppleTokenVerifier>();
            services.AddSingleton<IAppleTokenVerifier, FakeAppleVerifier>();
            services.RemoveAll<IFacebookTokenVerifier>();
            services.AddSingleton<IFacebookTokenVerifier, FakeFacebookVerifier>();

            // Capture notification calls instead of contacting the notifications service.
            services.AddHttpClient<NotifyClient>().ConfigurePrimaryHttpMessageHandler(() => Notifications);
        });
    }
}
