using Microsoft.AspNetCore.Http;

namespace ConsultHub.Shared.Errors;

/// <summary>
/// Expected, client-facing failure. Thrown from application code and converted to an
/// RFC 7807 problem response (with a stable machine-readable <see cref="Code"/>) by the
/// global exception handler. Anything else becomes a generic 500.
/// </summary>
public class AppException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }

    public AppException(int statusCode, string code, string message, Exception? inner = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public static AppException BadRequest(string code, string message) => new(StatusCodes.Status400BadRequest, code, message);
    public static AppException Unauthorized(string code, string message) => new(StatusCodes.Status401Unauthorized, code, message);
    public static AppException Forbidden(string code, string message) => new(StatusCodes.Status403Forbidden, code, message);
    public static AppException NotFound(string code, string message) => new(StatusCodes.Status404NotFound, code, message);
    public static AppException Conflict(string code, string message) => new(StatusCodes.Status409Conflict, code, message);
    public static AppException TooManyRequests(string code, string message) => new(StatusCodes.Status429TooManyRequests, code, message);
}
