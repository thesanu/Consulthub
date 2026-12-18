using System.Security.Claims;
using ConsultHub.Identity.Contracts;
using ConsultHub.Identity.Services;
using ConsultHub.Shared.Errors;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Security;

namespace ConsultHub.Identity.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth");

        auth.MapPost("/register", async (RegisterRequest request, AuthService svc, ITurnstileVerifier captcha, HttpContext http, CancellationToken ct) =>
        {
            await captcha.VerifyAsync(request.TurnstileToken, ClientIp(http), ct);
            await svc.RegisterAsync(request, ct);
            // Same answer whether or not the address was already registered.
            return Results.Accepted(value: new MessageResponse("If the address can be registered, a verification email is on its way."));
        });

        auth.MapPost("/verify-email", async (VerifyEmailRequest request, AuthService svc, CancellationToken ct) =>
        {
            await svc.VerifyEmailAsync(request.Token, ct);
            return Results.Ok(new MessageResponse("Email verified. You can now sign in."));
        });

        auth.MapPost("/resend-verification", async (EmailRequest request, AuthService svc, ITurnstileVerifier captcha, HttpContext http, CancellationToken ct) =>
        {
            await captcha.VerifyAsync(request.TurnstileToken, ClientIp(http), ct);
            await svc.ResendVerificationAsync(request.Email, ct);
            return Results.Accepted(value: new MessageResponse("If the account needs verification, a new email is on its way."));
        });

        auth.MapPost("/login", async (LoginRequest request, AuthService svc, ITurnstileVerifier captcha, HttpContext http, CancellationToken ct) =>
        {
            await captcha.VerifyAsync(request.TurnstileToken, ClientIp(http), ct);
            return Results.Ok(await svc.LoginAsync(request, ClientIp(http), ct));
        });

        auth.MapPost("/refresh", async (RefreshRequest request, AuthService svc, HttpContext http, CancellationToken ct) =>
            Results.Ok(await svc.RefreshAsync(request.RefreshToken, ClientIp(http), ct)));

        auth.MapPost("/logout", async (LogoutRequest request, AuthService svc, CancellationToken ct) =>
        {
            await svc.LogoutAsync(request.RefreshToken, ct);
            return Results.NoContent();
        });

        auth.MapPost("/forgot-password", async (EmailRequest request, AuthService svc, ITurnstileVerifier captcha, HttpContext http, CancellationToken ct) =>
        {
            await captcha.VerifyAsync(request.TurnstileToken, ClientIp(http), ct);
            await svc.ForgotPasswordAsync(request.Email, ct);
            return Results.Accepted(value: new MessageResponse("If an account exists for that address, a reset link is on its way."));
        });

        auth.MapPost("/reset-password", async (ResetPasswordRequest request, AuthService svc, CancellationToken ct) =>
        {
            await svc.ResetPasswordAsync(request.Token, request.NewPassword, ct);
            return Results.NoContent();
        });

        auth.MapPost("/google", async (GoogleLoginRequest request, AuthService svc, HttpContext http, CancellationToken ct) =>
            Results.Ok(await svc.GoogleLoginAsync(request, ClientIp(http), ct)));

        auth.MapPost("/apple", async (AppleLoginRequest request, AuthService svc, HttpContext http, CancellationToken ct) =>
            Results.Ok(await svc.AppleLoginAsync(request, ClientIp(http), ct)));

        auth.MapPost("/facebook", async (FacebookLoginRequest request, AuthService svc, HttpContext http, CancellationToken ct) =>
            Results.Ok(await svc.FacebookLoginAsync(request, ClientIp(http), ct)));

        // Sign in by phone: only for numbers already verified on an account.
        auth.MapPost("/phone/send", async (PhoneRequest request, AuthService svc, ITurnstileVerifier captcha, HttpContext http, CancellationToken ct) =>
        {
            await captcha.VerifyAsync(request.TurnstileToken, ClientIp(http), ct);
            await svc.SendPhoneLoginOtpAsync(request.Phone, ct);
            return Results.Accepted(value: new MessageResponse("If the number is registered, a code is on its way."));
        });
        auth.MapPost("/phone/login", async (PhoneOtpRequest request, AuthService svc, HttpContext http, CancellationToken ct) =>
            Results.Ok(await svc.PhoneLoginAsync(request.Phone, request.Otp, ClientIp(http), ct)));

        var me = app.MapGroup("").RequireAuthorization(JwtAuthExtensions.AuthenticatedPolicy);
        me.MapGet("/me", async (ClaimsPrincipal user, AuthService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetProfileAsync(UserId(user), ct)));
        me.MapPost("/me/phone/send", async (PhoneRequest request, ClaimsPrincipal user, AuthService svc, CancellationToken ct) =>
        {
            await svc.SendPhoneVerificationOtpAsync(UserId(user), request.Phone, ct);
            return Results.Accepted(value: new MessageResponse("We sent a code to that number."));
        });
        me.MapPost("/me/phone/verify", async (PhoneOtpRequest request, ClaimsPrincipal user, AuthService svc, CancellationToken ct) =>
            Results.Ok(await svc.ConfirmPhoneAsync(UserId(user), request.Phone, request.Otp, ct)));

        // Service-to-service (blocked at the gateway).
        app.MapGet("/internal/users/{id:guid}/contact", async (Guid id, AuthService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetContactAsync(id, ct))).RequireInternalKey();

        return app;
    }

    private static Guid UserId(ClaimsPrincipal user) =>
        user.GetUserId() ?? throw AppException.Unauthorized("invalid_token", "Invalid access token.");

    private static string? ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString();
}
