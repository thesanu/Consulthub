using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ConsultHub.Shared.Http;

/// <summary>
/// Reads or creates an X-Correlation-Id for every request, echoes it on the response, stores it for
/// problem responses, and adds it to the logging scope. Because the id is written back onto the request
/// headers, the reverse proxy forwards the same id to downstream services.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "ConsultHub.CorrelationId";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].FirstOrDefault();
        var id = IsAcceptable(incoming) ? incoming! : Guid.NewGuid().ToString("N");

        context.Request.Headers[HeaderName] = id;
        context.Items[ItemKey] = id;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = id;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            await next(context);
        }
    }

    // Accept only short, simple ids so a client cannot inject odd characters into logs.
    private static bool IsAcceptable(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Length <= MaxLength
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
