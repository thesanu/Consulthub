using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ConsultHub.Shared.Http;

/// <param name="Kind">welcome, payment_receipt, security_alert, ... (templates live in the notifications service)</param>
/// <param name="Data">Values merged into the template (amount, plan, name, ...).</param>
public sealed record NotifyRequest(Guid UserId, string Kind, IReadOnlyDictionary<string, string>? Data = null, string? Link = null);

/// <summary>Sends events to the notifications service. A failed notification must never break the caller, so errors are only logged.</summary>
public sealed class NotifyClient(HttpClient http, ILogger<NotifyClient> logger)
{
    public async Task NotifyAsync(NotifyRequest request)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("internal/notify", request);
            if (!response.IsSuccessStatusCode)
                logger.LogWarning("Notification '{Kind}' for {UserId} was rejected with {Status}.", request.Kind, request.UserId, (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Notification '{Kind}' for {UserId} could not be sent.", request.Kind, request.UserId);
        }
    }
}

public static class NotifyClientExtensions
{
    /// <summary>Registers <see cref="NotifyClient"/> using Services:Notifications (URL) and Internal:ApiKey.</summary>
    public static IServiceCollection AddNotifyClient(this IServiceCollection services, IConfiguration config)
    {
        var key = InternalApiKey.Require(config);
        services.AddHttpClient<NotifyClient>(c =>
        {
            c.BaseAddress = new Uri(config["Services:Notifications"] ?? "http://notifications:8080/");
            c.DefaultRequestHeaders.Add(InternalApiKey.HeaderName, key);
            c.Timeout = TimeSpan.FromSeconds(5);
        });
        return services;
    }
}
