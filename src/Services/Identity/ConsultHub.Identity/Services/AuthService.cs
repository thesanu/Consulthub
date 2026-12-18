using ConsultHub.Identity.Contracts;
using ConsultHub.Identity.Data;
using ConsultHub.Identity.Domain;
using ConsultHub.Identity.Options;
using ConsultHub.Logic.Security;
using ConsultHub.Shared.Errors;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ConsultHub.Identity.Services;

public sealed class AuthService(
    IdentityDbContext db,
    TokenService tokens,
    IPasswordHasher<User> hasher,
    IEmailSender email,
    IGoogleTokenVerifier google,
    IOptions<AppOptions> appOptions,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider clock,
    IPasswordBreachChecker breach,
    IOtpSender otpSender,
    IAppleTokenVerifier apple,
    IFacebookTokenVerifier facebook,
    IOptions<SecurityOptions> securityOptions,
    NotifyClient notify,
    ILogger<AuthService> logger)
{
    private readonly AppOptions _app = appOptions.Value;
    private readonly JwtOptions _jwt = jwtOptions.Value;

    // Verified against when the account does not exist, so response time does not reveal which emails are registered.
    private static readonly User DummyUser = new();
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(DummyUser, "not-a-real-password-1");

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static string Normalize(string email) => email.Trim().ToLowerInvariant();

    // ------------------------------------------------------------------ register / verify

    /// <summary>
    /// Always completes the same way whether or not the address is already registered
    /// (the endpoint answers 202 either way), so the form cannot be used to discover accounts.
    /// </summary>
    public async Task RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var address = Validation.Email(request.Email);
        Validation.Password(request.Password);
        await RejectBreachedPasswordAsync(request.Password!, ct);
        var name = Validation.FullName(request.FullName);
        var role = Validation.SignUpRole(request.Role);
        var normalized = Normalize(address);

        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct))
        {
            logger.LogInformation("Registration ignored: email already registered.");
            return;
        }

        var user = new User { Email = address, NormalizedEmail = normalized, FullName = name, Role = role, CreatedAt = Now };
        user.PasswordHash = hasher.HashPassword(user, request.Password!);
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two sign-ups for the same address at once: the unique index rejected the second.
            db.Entry(user).State = EntityState.Detached;
            if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct)) return;
            throw;
        }

        await SendVerificationEmailAsync(user, ct);
    }

    public async Task VerifyEmailAsync(string? token, CancellationToken ct)
    {
        var emailToken = await ConsumeEmailTokenAsync(token, EmailTokenPurpose.VerifyEmail, ct);
        var firstVerification = emailToken.User.EmailVerifiedAt is null;
        emailToken.User.EmailVerifiedAt ??= Now;
        await db.SaveChangesAsync(ct);
        if (firstVerification)
            await notify.NotifyAsync(new NotifyRequest(emailToken.User.Id, "welcome", new Dictionary<string, string> { ["name"] = emailToken.User.FullName }));
    }

    public async Task ResendVerificationAsync(string? address, CancellationToken ct)
    {
        var normalized = Normalize(Validation.Email(address));
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        if (user is { IsActive: true, IsEmailVerified: false })
            await SendVerificationEmailAsync(user, ct);
    }

    // ------------------------------------------------------------------ login / refresh / logout

    public async Task<AuthResponse> LoginAsync(LoginRequest request, string? ip, CancellationToken ct)
    {
        var normalized = Normalize(Validation.Email(request.Email));
        var password = request.Password ?? string.Empty;
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);

        if (user?.PasswordHash is null)
        {
            hasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            throw AppException.Unauthorized("invalid_credentials", "Incorrect email or password.");
        }

        if (user.LockoutUntil > Now)
        {
            throw AppException.TooManyRequests("account_locked",
                "Too many failed attempts. Try again in a few minutes or reset your password.");
        }

        var verification = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= _app.MaxFailedLogins)
            {
                user.LockoutUntil = Now.AddMinutes(_app.LockoutMinutes);
                user.FailedLoginCount = 0;
                logger.LogWarning("Account {UserId} locked after repeated failed logins.", user.Id);
            }
            await db.SaveChangesAsync(ct);
            throw AppException.Unauthorized("invalid_credentials", "Incorrect email or password.");
        }

        if (!user.IsActive)
            throw AppException.Forbidden("account_disabled", "This account has been disabled.");
        if (_app.RequireVerifiedEmail && !user.IsEmailVerified)
            throw AppException.Forbidden("email_not_verified", "Please verify your email address before signing in.");

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = hasher.HashPassword(user, password);

        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        user.LastLoginAt = Now;
        return await IssueTokensAsync(user, ip, replacing: null, ct);
    }

    public async Task<AuthResponse> RefreshAsync(string? refreshToken, string? ip, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw AppException.Unauthorized("invalid_refresh_token", "Your session has expired. Please sign in again.");

        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null)
            throw AppException.Unauthorized("invalid_refresh_token", "Your session has expired. Please sign in again.");

        if (stored.RevokedAt is not null)
        {
            // Just rotated (parallel requests): reject quietly. Later replay of a rotated token: assume theft, end all sessions.
            var justRotated = stored.ReplacedByTokenId is not null && stored.RevokedAt > Now.AddSeconds(-_app.ReuseGraceSeconds);
            if (!justRotated)
            {
                logger.LogWarning("Refresh token reuse detected for user {UserId}; revoking all sessions.", stored.UserId);
                await RevokeAllSessionsAsync(stored.UserId, ct);
            }
            throw AppException.Unauthorized("invalid_refresh_token", "Your session has expired. Please sign in again.");
        }

        if (stored.ExpiresAt <= Now || !stored.User.IsActive)
            throw AppException.Unauthorized("invalid_refresh_token", "Your session has expired. Please sign in again.");

        return await IssueTokensAsync(stored.User, ip, replacing: stored, ct);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return;
        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is { RevokedAt: null })
        {
            stored.RevokedAt = Now;
            await db.SaveChangesAsync(ct);
        }
    }

    // ------------------------------------------------------------------ password reset

    public async Task ForgotPasswordAsync(string? address, CancellationToken ct)
    {
        var normalized = Normalize(Validation.Email(address));
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        if (user is not { IsActive: true }) return;

        var token = await CreateEmailTokenAsync(user.Id, EmailTokenPurpose.ResetPassword, TimeSpan.FromMinutes(_app.ResetTokenMinutes), ct);
        var link = $"{_app.WebBaseUrl.TrimEnd('/')}/reset-password?token={token}";
        await TrySendAsync(EmailTemplates.PasswordReset(user.Email, user.FullName, link, _app.ResetTokenMinutes), ct);
    }

    public async Task ResetPasswordAsync(string? token, string? newPassword, CancellationToken ct)
    {
        Validation.Password(newPassword);
        await RejectBreachedPasswordAsync(newPassword!, ct);
        var emailToken = await ConsumeEmailTokenAsync(token, EmailTokenPurpose.ResetPassword, ct);
        var user = emailToken.User;

        user.PasswordHash = hasher.HashPassword(user, newPassword!);
        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        user.EmailVerifiedAt ??= Now; // they proved they own the mailbox

        var active = await db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAt == null).ToListAsync(ct);
        foreach (var session in active) session.RevokedAt = Now;

        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ google

    public async Task<AuthResponse> GoogleLoginAsync(GoogleLoginRequest request, string? ip, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.IdToken))
            throw AppException.BadRequest("validation_failed", "Missing Google token.");
        var role = Validation.SignUpRole(request.Role);

        var identity = await google.VerifyAsync(request.IdToken, ct);
        if (!identity.EmailVerified)
            throw AppException.Forbidden("email_not_verified", "Your Google account email is not verified.");

        var normalized = Normalize(identity.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.GoogleSubject == identity.Subject, ct)
                   ?? await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);

        if (user is null)
        {
            user = new User
            {
                Email = identity.Email.Trim(),
                NormalizedEmail = normalized,
                FullName = string.IsNullOrWhiteSpace(identity.Name) ? identity.Email.Split('@')[0] : identity.Name.Trim(),
                Role = role,
                GoogleSubject = identity.Subject,
                CreatedAt = Now,
                EmailVerifiedAt = Now
            };
            db.Users.Add(user);
        }
        else
        {
            user.GoogleSubject ??= identity.Subject;
            user.EmailVerifiedAt ??= Now;
        }

        if (!user.IsActive)
            throw AppException.Forbidden("account_disabled", "This account has been disabled.");

        user.LastLoginAt = Now;
        return await IssueTokensAsync(user, ip, replacing: null, ct);
    }

    // ------------------------------------------------------------------ profile

    public async Task<UserDto> GetProfileAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw AppException.NotFound("user_not_found", "Account not found.");
        return ToDto(user);
    }

    // ------------------------------------------------------------------ helpers

    private static UserDto ToDto(User u) => new(u.Id, u.Email, u.FullName, u.Role, u.IsEmailVerified, u.CreatedAt,
        u.PhoneVerifiedAt is null || u.PhoneNumber is null ? null : PhoneNumbers.Mask(u.PhoneNumber), u.PhoneVerifiedAt is not null);

    private async Task<AuthResponse> IssueTokensAsync(User user, string? ip, RefreshToken? replacing, CancellationToken ct)
    {
        var access = tokens.CreateAccessToken(user);
        var plain = TokenService.NewOpaqueToken();
        var refresh = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = TokenService.Hash(plain),
            CreatedAt = Now,
            ExpiresAt = Now.AddDays(_jwt.RefreshTokenDays),
            CreatedByIp = ip
        };
        db.RefreshTokens.Add(refresh);

        if (replacing is not null)
        {
            replacing.RevokedAt = Now;
            replacing.ReplacedByTokenId = refresh.Id;
        }

        await db.SaveChangesAsync(ct);
        return new AuthResponse(access.Token, access.ExpiresAt, plain, refresh.ExpiresAt, ToDto(user));
    }

    private async Task RevokeAllSessionsAsync(Guid userId, CancellationToken ct)
    {
        var active = await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var session in active) session.RevokedAt = Now;
        await db.SaveChangesAsync(ct);
    }

    private async Task SendVerificationEmailAsync(User user, CancellationToken ct)
    {
        var token = await CreateEmailTokenAsync(user.Id, EmailTokenPurpose.VerifyEmail, TimeSpan.FromHours(_app.VerificationTokenHours), ct);
        var link = $"{_app.WebBaseUrl.TrimEnd('/')}/verify-email?token={token}";
        await TrySendAsync(EmailTemplates.Verification(user.Email, user.FullName, link, _app.VerificationTokenHours), ct);
    }

    /// <summary>Creates a new one-time token and invalidates earlier unused ones of the same kind. Returns the plain token.</summary>
    private async Task<string> CreateEmailTokenAsync(Guid userId, string purpose, TimeSpan lifetime, CancellationToken ct)
    {
        var now = Now;
        var older = await db.EmailTokens.Where(t => t.UserId == userId && t.Purpose == purpose && t.UsedAt == null).ToListAsync(ct);
        foreach (var token in older) token.UsedAt = now;

        var plain = TokenService.NewOpaqueToken();
        db.EmailTokens.Add(new EmailToken
        {
            UserId = userId,
            Purpose = purpose,
            TokenHash = TokenService.Hash(plain),
            CreatedAt = now,
            ExpiresAt = now.Add(lifetime)
        });
        await db.SaveChangesAsync(ct);
        return plain;
    }

    private async Task<EmailToken> ConsumeEmailTokenAsync(string? token, string purpose, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw AppException.BadRequest("invalid_token", "This link is invalid or has expired.");

        var hash = TokenService.Hash(token);
        var stored = await db.EmailTokens.Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == hash && t.Purpose == purpose, ct);

        if (stored is null || stored.UsedAt is not null || stored.ExpiresAt <= Now)
            throw AppException.BadRequest("invalid_token", "This link is invalid or has expired.");

        stored.UsedAt = Now;
        return stored;
    }

    /// <summary>A failed email must not fail the request (the user can ask for another link); it is logged for operators.</summary>
    private async Task TrySendAsync(EmailMessage message, CancellationToken ct)
    {
        try
        {
            await email.SendAsync(message, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to send '{Subject}' email.", message.Subject);
        }
    }

    // ------------------------------------------------------------------ breached passwords
    private async Task RejectBreachedPasswordAsync(string password, CancellationToken ct)
    {
        if (securityOptions.Value.BlockBreachedPasswords && await breach.IsBreachedAsync(password, ct))
            throw AppException.BadRequest("password_breached", "That password has appeared in a known data breach. Please choose a different one.");
    }

    // ------------------------------------------------------------------ Apple and Facebook
    public async Task<AuthResponse> AppleLoginAsync(AppleLoginRequest request, string? ip, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.IdToken)) throw AppException.BadRequest("validation_failed", "Missing Apple token.");
        var role = Validation.SignUpRole(request.Role);
        var identity = await apple.VerifyAsync(request.IdToken, ct);
        var named = string.IsNullOrWhiteSpace(request.FullName) ? identity : identity with { Name = request.FullName.Trim() };
        return await SocialLoginAsync("apple", named, trustEmail: identity.EmailVerified, role, ip, ct);
    }

    public async Task<AuthResponse> FacebookLoginAsync(FacebookLoginRequest request, string? ip, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.AccessToken)) throw AppException.BadRequest("validation_failed", "Missing Facebook token.");
        var role = Validation.SignUpRole(request.Role);
        var identity = await facebook.VerifyAsync(request.AccessToken, ct);
        return await SocialLoginAsync("facebook", identity, trustEmail: false, role, ip, ct);
    }

    /// <summary>
    /// Finds the account by the provider's stable subject id. A first-time login may link to an existing account with the same
    /// email only when the provider vouches for that email (Apple does, Facebook does not), otherwise it is refused so nobody can
    /// take over an account by registering its email address at a weaker provider.
    /// </summary>
    private async Task<AuthResponse> SocialLoginAsync(string provider, SocialIdentity identity, bool trustEmail, string role, string? ip, CancellationToken ct)
    {
        var user = provider == "apple"
            ? await db.Users.SingleOrDefaultAsync(u => u.AppleSubject == identity.Subject, ct)
            : await db.Users.SingleOrDefaultAsync(u => u.FacebookSubject == identity.Subject, ct);

        if (user is null)
        {
            if (string.IsNullOrWhiteSpace(identity.Email))
                throw AppException.BadRequest("email_required", "We need an email address from your account to continue. Share your email or sign up with email instead.");

            var normalized = Normalize(identity.Email);
            var existing = await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
            if (existing is not null)
            {
                if (!trustEmail)
                    throw AppException.Conflict("account_exists", "An account with this email already exists. Sign in with your password or Google first.");
                user = existing;
            }
            else
            {
                user = new User
                {
                    Email = identity.Email.Trim(), NormalizedEmail = normalized,
                    FullName = string.IsNullOrWhiteSpace(identity.Name) ? identity.Email.Split('@')[0] : identity.Name.Trim(),
                    Role = role, CreatedAt = Now, EmailVerifiedAt = trustEmail ? Now : null
                };
                db.Users.Add(user);
            }
        }

        if (provider == "apple") user.AppleSubject ??= identity.Subject; else user.FacebookSubject ??= identity.Subject;
        if (trustEmail) user.EmailVerifiedAt ??= Now;
        if (!user.IsActive) throw AppException.Forbidden("account_disabled", "This account has been disabled.");

        user.LastLoginAt = Now;
        return await IssueTokensAsync(user, ip, replacing: null, ct);
    }

    // ------------------------------------------------------------------ phone (SMS OTP)
    private static string RequirePhone(string? raw) =>
        PhoneNumbers.Normalize(raw) ?? throw AppException.BadRequest("validation_failed", "Enter a valid mobile number (for India: 10 digits, or include +country code).");

    private static string RequireOtp(string? otp)
    {
        var code = otp?.Trim() ?? "";
        if (code.Length is < 4 or > 8 || !code.All(char.IsAsciiDigit))
            throw AppException.BadRequest("validation_failed", "Enter the code from the SMS.");
        return code;
    }

    /// <summary>Limits SMS sends per number (cost and abuse control).</summary>
    private async Task ThrottlePhoneAsync(string phone, CancellationToken ct)
    {
        var security = securityOptions.Value;
        var now = Now;
        var row = await db.PhoneChallenges.SingleOrDefaultAsync(c => c.Phone == phone, ct);
        if (row is null) { row = new PhoneChallenge { Phone = phone, WindowStartedAt = now }; db.PhoneChallenges.Add(row); }

        if (row.SendsInWindow > 0 && (now - row.LastSentAt).TotalSeconds < security.PhoneMinSecondsBetweenSends)
            throw AppException.TooManyRequests("otp_too_soon", "Please wait a moment before asking for another code.");
        if ((now - row.WindowStartedAt).TotalHours >= 1) { row.WindowStartedAt = now; row.SendsInWindow = 0; }
        if (row.SendsInWindow >= security.PhoneMaxSendsPerHour)
            throw AppException.TooManyRequests("otp_limit", "Too many codes requested. Try again in an hour.");

        row.SendsInWindow++;
        row.LastSentAt = now;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Sign-in by phone: works only for numbers already verified on an account. Always answers the same way.</summary>
    public async Task SendPhoneLoginOtpAsync(string? rawPhone, CancellationToken ct)
    {
        var phone = RequirePhone(rawPhone);
        var exists = await db.Users.AnyAsync(u => u.PhoneNumber == phone && u.PhoneVerifiedAt != null && u.IsActive, ct);
        if (!exists) return;
        await ThrottlePhoneAsync(phone, ct);
        await otpSender.SendAsync(phone, ct);
    }

    public async Task<AuthResponse> PhoneLoginAsync(string? rawPhone, string? rawOtp, string? ip, CancellationToken ct)
    {
        var phone = RequirePhone(rawPhone);
        var otp = RequireOtp(rawOtp);
        var user = await db.Users.SingleOrDefaultAsync(u => u.PhoneNumber == phone && u.PhoneVerifiedAt != null, ct);
        if (user is null || !await otpSender.VerifyAsync(phone, otp, ct))
            throw AppException.Unauthorized("invalid_otp", "That code is incorrect or has expired.");
        if (!user.IsActive) throw AppException.Forbidden("account_disabled", "This account has been disabled.");

        user.LastLoginAt = Now;
        return await IssueTokensAsync(user, ip, replacing: null, ct);
    }

    /// <summary>Signed-in user adds a phone number: step 1, send the code.</summary>
    public async Task SendPhoneVerificationOtpAsync(Guid userId, string? rawPhone, CancellationToken ct)
    {
        var phone = RequirePhone(rawPhone);
        if (await db.Users.AnyAsync(u => u.PhoneNumber == phone && u.PhoneVerifiedAt != null && u.Id != userId, ct))
            throw AppException.Conflict("phone_in_use", "That number is already linked to another account.");
        await ThrottlePhoneAsync(phone, ct);
        await otpSender.SendAsync(phone, ct);
    }

    /// <summary>Step 2: confirm the code and attach the number to the account.</summary>
    public async Task<UserDto> ConfirmPhoneAsync(Guid userId, string? rawPhone, string? rawOtp, CancellationToken ct)
    {
        var phone = RequirePhone(rawPhone);
        var otp = RequireOtp(rawOtp);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct) ?? throw AppException.NotFound("user_not_found", "Account not found.");
        if (!await otpSender.VerifyAsync(phone, otp, ct))
            throw AppException.BadRequest("invalid_otp", "That code is incorrect or has expired.");

        user.PhoneNumber = phone;
        user.PhoneVerifiedAt = Now;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw AppException.Conflict("phone_in_use", "That number is already linked to another account."); }
        return ToDto(user);
    }

    // ------------------------------------------------------------------ contact details for the notifications service
    public async Task<ContactDto> GetContactAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw AppException.NotFound("user_not_found", "Account not found.");
        return new ContactDto(user.Id, user.Email, user.FullName, user.PhoneVerifiedAt is null ? null : user.PhoneNumber);
    }
}
