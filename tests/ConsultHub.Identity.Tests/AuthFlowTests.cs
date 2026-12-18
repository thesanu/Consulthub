using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ConsultHub.Identity.Tests;

public class AuthFlowTests(IdentityFactory factory) : IClassFixture<IdentityFactory>
{
    private const string Password = "Passw0rd!234";
    private readonly HttpClient _client = factory.CreateClient();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private Task<HttpResponseMessage> Post(string url, object body) => _client.PostAsJsonAsync(url, body);

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>());

    private async Task RegisterAsync(string email, string password = Password, string? role = null)
    {
        var response = await Post("/auth/register", new { email, password, fullName = "Test User", role });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private async Task RegisterAndVerifyAsync(string email, string password = Password, string? role = null)
    {
        await RegisterAsync(email, password, role);
        var verify = await Post("/auth/verify-email", new { token = factory.Emails.LastToken(email) });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
    }

    private async Task<JsonElement> LoginOkAsync(string email, string password = Password)
    {
        var response = await Post("/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Json(response);
    }

    [Fact]
    public async Task Register_verify_login_and_me_work_end_to_end()
    {
        var email = NewEmail();
        await RegisterAndVerifyAsync(email, role: "student");

        var login = await LoginOkAsync(email);
        Assert.Equal("student", login.GetProperty("user").GetProperty("role").GetString());
        Assert.True(login.GetProperty("user").GetProperty("emailVerified").GetBoolean());

        using var request = new HttpRequestMessage(HttpMethod.Get, "/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.GetProperty("accessToken").GetString());
        var me = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(email, (await Json(me)).GetProperty("email").GetString());
    }

    [Fact]
    public async Task Login_is_blocked_until_email_is_verified()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var response = await Post("/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("email_not_verified", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Verification_link_can_only_be_used_once()
    {
        var email = NewEmail();
        await RegisterAndVerifyAsync(email);

        var again = await Post("/auth/verify-email", new { token = factory.Emails.LastToken(email) });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("invalid_token", (await Json(again)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Registering_an_existing_email_looks_identical_and_sends_nothing_new()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var before = factory.Emails.CountTo(email);

        await RegisterAsync(email); // still 202

        Assert.Equal(before, factory.Emails.CountTo(email));
    }

    [Theory]
    [InlineData("short1", null)]                 // too short
    [InlineData("onlyletterspassword", null)]    // no digit
    [InlineData("Passw0rd!234", "super_admin")]  // privileged role
    public async Task Register_rejects_invalid_input(string password, string? role)
    {
        var response = await Post("/auth/register", new { email = NewEmail(), password, fullName = "Test User", role });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Wrong_password_is_rejected_and_account_locks_after_five_failures()
    {
        var email = NewEmail();
        await RegisterAndVerifyAsync(email);

        for (var i = 0; i < 5; i++)
        {
            var bad = await Post("/auth/login", new { email, password = "WrongPassw0rd!" });
            Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        }

        // Even the correct password is refused while locked.
        var locked = await Post("/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.Equal("account_locked", (await Json(locked)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Unknown_email_gets_the_same_error_as_a_wrong_password()
    {
        var response = await Post("/auth/login", new { email = NewEmail(), password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_credentials", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Refresh_rotates_tokens_and_reuse_of_an_old_token_ends_the_session()
    {
        var email = NewEmail();
        await RegisterAndVerifyAsync(email);
        var first = (await LoginOkAsync(email)).GetProperty("refreshToken").GetString();

        var rotated = await Post("/auth/refresh", new { refreshToken = first });
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var second = (await Json(rotated)).GetProperty("refreshToken").GetString();
        Assert.NotEqual(first, second);

        // Replaying the first (already rotated) token is treated as theft...
        var replay = await Post("/auth/refresh", new { refreshToken = first });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        // ...and the newest token is revoked too.
        var afterReplay = await Post("/auth/refresh", new { refreshToken = second });
        Assert.Equal(HttpStatusCode.Unauthorized, afterReplay.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var email = NewEmail();
        await RegisterAndVerifyAsync(email);
        var refresh = (await LoginOkAsync(email)).GetProperty("refreshToken").GetString();

        var logout = await Post("/auth/logout", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var afterLogout = await Post("/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    [Fact]
    public async Task Password_reset_changes_the_password_and_ends_existing_sessions()
    {
        var email = NewEmail();
        await RegisterAndVerifyAsync(email);
        var oldRefresh = (await LoginOkAsync(email)).GetProperty("refreshToken").GetString();

        var forgot = await Post("/auth/forgot-password", new { email });
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);

        const string newPassword = "BrandNewPassw0rd!";
        var reset = await Post("/auth/reset-password", new { token = factory.Emails.LastToken(email), newPassword });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/auth/login", new { email, password = Password })).StatusCode);
        await LoginOkAsync(email, newPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/auth/refresh", new { refreshToken = oldRefresh })).StatusCode);
    }

    [Fact]
    public async Task Forgot_password_for_unknown_email_still_answers_202_and_sends_nothing()
    {
        var email = NewEmail();
        var response = await Post("/auth/forgot-password", new { email });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(0, factory.Emails.CountTo(email));
    }

    [Fact]
    public async Task Google_login_creates_a_verified_user_and_returns_tokens()
    {
        var response = await Post("/auth/google", new { idToken = "good-google-token", role = "individual" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await Json(response);
        Assert.Equal("gina@example.com", body.GetProperty("user").GetProperty("email").GetString());
        Assert.True(body.GetProperty("user").GetProperty("emailVerified").GetBoolean());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("accessToken").GetString()));
    }

    [Fact]
    public async Task Google_login_rejects_an_invalid_token()
    {
        var response = await Post("/auth/google", new { idToken = "garbage" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_requires_a_valid_access_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/me")).StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not.a.token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Seeded_admin_can_sign_in_as_super_admin()
    {
        var login = await LoginOkAsync(IdentityFactory.AdminEmail, IdentityFactory.AdminPassword);
        Assert.Equal("super_admin", login.GetProperty("user").GetProperty("role").GetString());
    }

    private async Task<HttpRequestMessage> AdminRequestAsync(HttpMethod method, string url, object? body = null)
    {
        var admin = await LoginOkAsync(IdentityFactory.AdminEmail, IdentityFactory.AdminPassword);
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", admin.GetProperty("accessToken").GetString());
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }

    [Fact]
    public async Task Admin_can_list_users_and_regular_users_cannot()
    {
        var email = NewEmail();
        await RegisterAndVerifyAsync(email);

        var list = await _client.SendAsync(await AdminRequestAsync(HttpMethod.Get, $"/admin/users?q={email}"));
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(1, (await Json(list)).GetProperty("total").GetInt32());

        var userToken = (await LoginOkAsync(email)).GetProperty("accessToken").GetString();
        using var forbidden = new HttpRequestMessage(HttpMethod.Get, "/admin/users");
        forbidden.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(forbidden)).StatusCode);
    }

    [Fact]
    public async Task Admin_can_change_a_role_and_disable_an_account()
    {
        var email = NewEmail();
        await RegisterAndVerifyAsync(email);
        var userId = (await LoginOkAsync(email)).GetProperty("user").GetProperty("id").GetString();

        var promote = await _client.SendAsync(await AdminRequestAsync(HttpMethod.Patch, $"/admin/users/{userId}", new { role = "college_admin" }));
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);
        Assert.Equal("college_admin", (await LoginOkAsync(email)).GetProperty("user").GetProperty("role").GetString());

        var disable = await _client.SendAsync(await AdminRequestAsync(HttpMethod.Patch, $"/admin/users/{userId}", new { isActive = false }));
        Assert.Equal(HttpStatusCode.NoContent, disable.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post("/auth/login", new { email, password = Password })).StatusCode);
    }

    [Fact]
    public async Task Admin_cannot_assign_unknown_roles()
    {
        var email = NewEmail();
        await RegisterAndVerifyAsync(email);
        var userId = (await LoginOkAsync(email)).GetProperty("user").GetProperty("id").GetString();

        var response = await _client.SendAsync(await AdminRequestAsync(HttpMethod.Patch, $"/admin/users/{userId}", new { role = "emperor" }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Health_endpoints_respond()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/ready")).StatusCode);
    }
}
