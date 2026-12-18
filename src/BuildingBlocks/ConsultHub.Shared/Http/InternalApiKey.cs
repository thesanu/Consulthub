using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ConsultHub.Shared.Http;

/// <summary>
/// Service-to-service authentication: internal endpoints require the shared secret in X-Internal-Key
/// (config Internal:ApiKey). The gateway blocks /internal/ paths, so browsers can never reach them.
/// </summary>
public static class InternalApiKey
{
    public const string HeaderName = "X-Internal-Key";
    public const string ConfigKey = "Internal:ApiKey";
    public const int MinLength = 24;

    public static string Require(IConfiguration configuration)
    {
        var key = configuration[ConfigKey];
        if (string.IsNullOrWhiteSpace(key) || key.Length < MinLength)
            throw new InvalidOperationException($"{ConfigKey} must be set to a secret of at least {MinLength} characters (env var Internal__ApiKey / INTERNAL_API_KEY).");
        return key;
    }

    public static TBuilder RequireInternalKey<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var expected = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()[ConfigKey] ?? string.Empty;
            var provided = context.HttpContext.Request.Headers[HeaderName].FirstOrDefault() ?? string.Empty;

            var ok = expected.Length >= MinLength && CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(provided));

            return ok ? await next(context) : Results.Unauthorized();
        });
}
