using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ConsultHub.Shared.Errors;
using Microsoft.Extensions.Options;

namespace ConsultHub.Billing.Services;

public sealed class RazorpayOptions
{
    public string KeyId { get; set; } = string.Empty;
    public string KeySecret { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
}

public sealed class BillingOptions
{
    /// <summary>Lets you test the whole purchase flow with no Razorpay account. Never enable in production.</summary>
    public bool AllowMockPayments { get; set; }
}

public sealed record ProviderOrder(string Id);

public interface IPaymentGateway
{
    string Name { get; }
    string? KeyId { get; }
    Task<ProviderOrder> CreateOrderAsync(long amountPaise, string currency, string receipt, CancellationToken ct);
    Task RefundAsync(string paymentId, long amountPaise, CancellationToken ct);
}

/// <summary>Razorpay REST API (orders + refunds). No SDK needed.</summary>
public sealed class RazorpayGateway(HttpClient http, IOptions<RazorpayOptions> options, ILogger<RazorpayGateway> logger) : IPaymentGateway
{
    private readonly RazorpayOptions _o = options.Value;
    public string Name => "razorpay";
    public string? KeyId => _o.KeyId;

    private HttpRequestMessage Build(string path, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"https://api.razorpay.com/v1/{path}") { Content = JsonContent.Create(body) };
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_o.KeyId}:{_o.KeySecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
        return request;
    }

    public async Task<ProviderOrder> CreateOrderAsync(long amountPaise, string currency, string receipt, CancellationToken ct)
    {
        using var request = Build("orders", new { amount = amountPaise, currency, receipt });
        using var response = await http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Razorpay order creation failed: {Status} {Body}", (int)response.StatusCode, text);
            throw new AppException(502, "payment_provider_error", "We could not start the payment. Please try again.");
        }
        using var doc = JsonDocument.Parse(text);
        return new ProviderOrder(doc.RootElement.GetProperty("id").GetString()!);
    }

    public async Task RefundAsync(string paymentId, long amountPaise, CancellationToken ct)
    {
        using var request = Build($"payments/{Uri.EscapeDataString(paymentId)}/refund", new { amount = amountPaise });
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Razorpay refund failed: {Status} {Body}", (int)response.StatusCode, await response.Content.ReadAsStringAsync(ct));
            throw new AppException(502, "payment_provider_error", "The refund could not be processed by the payment provider.");
        }
    }
}

/// <summary>Used when no Razorpay keys are configured (development and demos).</summary>
public sealed class MockGateway : IPaymentGateway
{
    public string Name => "mock";
    public string? KeyId => null;
    public Task<ProviderOrder> CreateOrderAsync(long amountPaise, string currency, string receipt, CancellationToken ct) =>
        Task.FromResult(new ProviderOrder("order_mock_" + Guid.NewGuid().ToString("N")[..14]));
    public Task RefundAsync(string paymentId, long amountPaise, CancellationToken ct) => Task.CompletedTask;
}
