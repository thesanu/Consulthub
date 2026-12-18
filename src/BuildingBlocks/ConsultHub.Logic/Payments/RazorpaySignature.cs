using System.Security.Cryptography;
using System.Text;

namespace ConsultHub.Logic.Payments;

public static class RazorpaySignature
{
    /// <summary>Checkout callback: HMAC-SHA256 of "order_id|payment_id" with the key secret.</summary>
    public static bool VerifyPayment(string orderId, string paymentId, string signature, string keySecret) =>
        VerifyHex($"{orderId}|{paymentId}", signature, keySecret);

    /// <summary>Webhook: HMAC-SHA256 of the raw request body with the webhook secret.</summary>
    public static bool VerifyWebhook(string rawBody, string signature, string webhookSecret) =>
        VerifyHex(rawBody, signature, webhookSecret);

    private static bool VerifyHex(string payload, string signature, string secret)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(signature)) return false;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signature.Trim().ToLowerInvariant()));
    }

    public static string Sign(string payload, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }
}
