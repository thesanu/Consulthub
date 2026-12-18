namespace ConsultHub.Logic.Billing;

/// <summary>
/// Estimated provider cost for tracking margins. USD per million tokens (standard-length prompts).
/// Prices change: check the provider's pricing page and update here.
/// </summary>
public static class ModelPricing
{
    private static readonly Dictionary<string, (double In, double Out)> PerMillionUsd = new(StringComparer.OrdinalIgnoreCase)
    {
        ["claude-haiku-5-5"] = (0.10, 0.50),
        ["claude-sonnet-5-5"] = (2.00, 10.00),
        ["gpt-4o-mini"] = (0.15, 0.60),
        ["gpt-4o"] = (2.50, 10.00)
    };

    /// <summary>Cost in millionths of a US dollar (tokens x USD-per-million = micro-dollars).</summary>
    public static long CostMicros(string model, int inputTokens, int outputTokens)
    {
        var price = PerMillionUsd.TryGetValue(model, out var p) ? p : PerMillionUsd["claude-sonnet-5-5"];
        return (long)Math.Round(inputTokens * price.In + outputTokens * price.Out);
    }
}
