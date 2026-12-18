namespace ConsultHub.Identity.Contracts;

public sealed record RegisterRequest(string? Email, string? Password, string? FullName, string? Role, string? TurnstileToken = null);
public sealed record LoginRequest(string? Email, string? Password, string? TurnstileToken = null);
public sealed record RefreshRequest(string? RefreshToken);
public sealed record LogoutRequest(string? RefreshToken);
public sealed record VerifyEmailRequest(string? Token);
public sealed record EmailRequest(string? Email, string? TurnstileToken = null);
public sealed record ResetPasswordRequest(string? Token, string? NewPassword);
public sealed record GoogleLoginRequest(string? IdToken, string? Role);

public sealed record UserDto(Guid Id, string Email, string FullName, string Role, bool EmailVerified, DateTime CreatedAt, string? Phone = null, bool PhoneVerified = false);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    UserDto User);

public sealed record AppleLoginRequest(string? IdToken, string? FullName, string? Role);
public sealed record FacebookLoginRequest(string? AccessToken, string? Role);
public sealed record PhoneRequest(string? Phone, string? TurnstileToken = null);
public sealed record PhoneOtpRequest(string? Phone, string? Otp);
public sealed record ContactDto(Guid UserId, string Email, string FullName, string? Phone);

public sealed record MessageResponse(string Message);
