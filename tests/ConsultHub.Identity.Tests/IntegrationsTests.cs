using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ConsultHub.Identity.Tests;

public class SocialAndPhoneTests(IdentityFactory factory) : IClassFixture<IdentityFactory>
{
    private const string Password = "Passw0rd!234";
    private readonly HttpClient _client = factory.CreateClient();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";
    private static string NewPhone() => "9" + Random.Shared.NextInt64(100000000, 999999999);

    private Task<HttpResponseMessage> Post(string url, object body, string? bearer = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        if (bearer is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return _client.SendAsync(request);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<(string Email, string Token, string UserId)> SignedInUserAsync()
    {
        var email = NewEmail();
        await Post("/auth/register", new { email, password = Password, fullName = "Test User" });
        await Post("/auth/verify-email", new { token = factory.Emails.LastToken(email) });
        var login = await Json(await Post("/auth/login", new { email, password = Password }));
        return (email, login.GetProperty("accessToken").GetString()!, login.GetProperty("user").GetProperty("id").GetString()!);
    }

    [Fact]
    public async Task Breached_passwords_are_refused_at_sign_up()
    {
        var response = await Post("/auth/register", new { email = NewEmail(), password = "BreachedPassw0rd1", fullName = "Test User" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("password_breached", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Welcome_notification_is_requested_once_the_email_is_verified()
    {
        var before = factory.Notifications.Bodies.Count(b => b.Contains("welcome"));
        await SignedInUserAsync();
        Assert.Equal(before + 1, factory.Notifications.Bodies.Count(b => b.Contains("welcome")));
    }

    [Fact]
    public async Task Phone_can_be_verified_then_used_to_sign_in()
    {
        var (_, token, userId) = await SignedInUserAsync();
        var phone = NewPhone();

        Assert.Equal(HttpStatusCode.Accepted, (await Post("/me/phone/send", new { phone }, token)).StatusCode);
        var verify = await Post("/me/phone/verify", new { phone, otp = FakeOtpSender.Code }, token);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var user = await Json(verify);
        Assert.True(user.GetProperty("phoneVerified").GetBoolean());
        Assert.DoesNotContain(phone, user.GetProperty("phone").GetString()); // only a masked number is ever returned

        Assert.Equal(HttpStatusCode.Accepted, (await Post("/auth/phone/send", new { phone })).StatusCode);
        var login = await Post("/auth/phone/login", new { phone, otp = FakeOtpSender.Code });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(userId, (await Json(login)).GetProperty("user").GetProperty("id").GetString());
    }

    [Fact]
    public async Task Wrong_code_is_rejected_and_unknown_numbers_look_the_same_as_known_ones()
    {
        var (_, token, _) = await SignedInUserAsync();
        var phone = NewPhone();
        await Post("/me/phone/send", new { phone }, token);

        var wrong = await Post("/me/phone/verify", new { phone, otp = "000000" }, token);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal("invalid_otp", (await Json(wrong)).GetProperty("code").GetString());

        var sentBefore = factory.Otp.Sent.Count;
        var unknown = await Post("/auth/phone/send", new { phone = NewPhone() });
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(sentBefore, factory.Otp.Sent.Count); // nothing is texted to numbers that have no account
    }

    [Fact]
    public async Task Asking_for_codes_too_quickly_is_throttled()
    {
        var (_, token, _) = await SignedInUserAsync();
        var phone = NewPhone();
        Assert.Equal(HttpStatusCode.Accepted, (await Post("/me/phone/send", new { phone }, token)).StatusCode);
        var second = await Post("/me/phone/send", new { phone }, token);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal("otp_too_soon", (await Json(second)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_phone_number_belongs_to_one_account()
    {
        var phone = NewPhone();
        var (_, tokenA, _) = await SignedInUserAsync();
        await Post("/me/phone/send", new { phone }, tokenA);
        await Post("/me/phone/verify", new { phone, otp = FakeOtpSender.Code }, tokenA);

        var (_, tokenB, _) = await SignedInUserAsync();
        var response = await Post("/me/phone/send", new { phone }, tokenB);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("phone_in_use", (await Json(response)).GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("abc")]
    public async Task Invalid_phone_numbers_are_rejected(string phone)
    {
        var (_, token, _) = await SignedInUserAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("/me/phone/send", new { phone }, token)).StatusCode);
    }

    [Fact]
    public async Task Apple_creates_a_verified_account_and_links_to_an_existing_one_with_the_same_verified_email()
    {
        var fresh = NewEmail();
        var created = await Post("/auth/apple", new { idToken = $"apple:sub-{Guid.NewGuid():N}:{fresh}:true", fullName = "Apple User" });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.True((await Json(created)).GetProperty("user").GetProperty("emailVerified").GetBoolean());

        var (email, _, existingId) = await SignedInUserAsync();
        var linked = await Post("/auth/apple", new { idToken = $"apple:sub-{Guid.NewGuid():N}:{email}:true" });
        Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
        Assert.Equal(existingId, (await Json(linked)).GetProperty("user").GetProperty("id").GetString());
    }

    [Fact]
    public async Task Facebook_cannot_take_over_an_existing_account_by_email()
    {
        var (email, _, _) = await SignedInUserAsync();
        var response = await Post("/auth/facebook", new { accessToken = $"fb:fbsub-{Guid.NewGuid():N}:{email}" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("account_exists", (await Json(response)).GetProperty("code").GetString());

        var fresh = await Post("/auth/facebook", new { accessToken = $"fb:fbsub-{Guid.NewGuid():N}:{NewEmail()}" });
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
    }

    [Fact]
    public async Task Invalid_social_tokens_are_rejected()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/auth/apple", new { idToken = "garbage" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/auth/facebook", new { accessToken = "garbage" })).StatusCode);
    }

    [Fact]
    public async Task Internal_contact_lookup_needs_the_internal_key()
    {
        var (email, _, userId) = await SignedInUserAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync($"/internal/users/{userId}/contact")).StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/internal/users/{userId}/contact");
        request.Headers.Add("X-Internal-Key", IdentityFactory.InternalKey);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(email, (await Json(response)).GetProperty("email").GetString());
    }
}

public class CaptchaTests(CaptchaFactory factory) : IClassFixture<CaptchaFactory>
{
    [Fact]
    public async Task Sign_up_and_login_need_the_bot_check_when_it_is_enabled()
    {
        var client = factory.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";

        var without = await client.PostAsJsonAsync("/auth/register", new { email, password = "Passw0rd!234", fullName = "Test User" });
        Assert.Equal(HttpStatusCode.BadRequest, without.StatusCode);
        Assert.Equal("captcha_failed", (await without.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var with = await client.PostAsJsonAsync("/auth/register", new { email, password = "Passw0rd!234", fullName = "Test User", turnstileToken = "ok-token" });
        Assert.Equal(HttpStatusCode.Accepted, with.StatusCode);

        var login = await client.PostAsJsonAsync("/auth/login", new { email, password = "x" });
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
    }
}
