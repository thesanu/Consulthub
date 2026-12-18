namespace ConsultHub.Logic.Billing;

public enum CouponType { Percent, Fixed, TrialDays }

public sealed record CouponInfo(
    string Code, CouponType Type, int Value, int MaxRedemptions, int Redeemed,
    DateTime? ValidFrom, DateTime? ValidTo, string? PlanId, bool Active);

public sealed record CouponEvaluation(bool Valid, string? ErrorCode, long FinalPricePaise, int TrialDays)
{
    public static CouponEvaluation Invalid(string code, long price) => new(false, code, price, 0);
}

public static class CouponMath
{
    /// <summary>Razorpay does not accept orders below Rs 1 (100 paise).</summary>
    public const long MinChargePaise = 100;

    public static CouponEvaluation Evaluate(CouponInfo c, string planId, long pricePaise, DateTime nowUtc, bool alreadyUsedByUser)
    {
        if (!c.Active) return CouponEvaluation.Invalid("coupon_invalid", pricePaise);
        if ((c.ValidFrom is { } from && nowUtc < from) || (c.ValidTo is { } to && nowUtc > to))
            return CouponEvaluation.Invalid("coupon_expired", pricePaise);
        if (c.MaxRedemptions > 0 && c.Redeemed >= c.MaxRedemptions)
            return CouponEvaluation.Invalid("coupon_exhausted", pricePaise);
        if (c.PlanId is not null && !string.Equals(c.PlanId, planId, StringComparison.OrdinalIgnoreCase))
            return CouponEvaluation.Invalid("coupon_not_applicable", pricePaise);
        if (alreadyUsedByUser) return CouponEvaluation.Invalid("coupon_already_used", pricePaise);

        switch (c.Type)
        {
            case CouponType.TrialDays:
                return c.Value > 0 ? new CouponEvaluation(true, null, 0, c.Value) : CouponEvaluation.Invalid("coupon_invalid", pricePaise);
            case CouponType.Percent:
                if (c.Value is < 1 or > 100) return CouponEvaluation.Invalid("coupon_invalid", pricePaise);
                return new CouponEvaluation(true, null, Clamp(pricePaise - pricePaise * c.Value / 100), 0);
            case CouponType.Fixed:
                if (c.Value < 1) return CouponEvaluation.Invalid("coupon_invalid", pricePaise);
                return new CouponEvaluation(true, null, Clamp(pricePaise - c.Value), 0);
            default:
                return CouponEvaluation.Invalid("coupon_invalid", pricePaise);
        }
    }

    // 0 stays free; anything between 1 and 99 paise is raised to the gateway minimum.
    private static long Clamp(long price) => price <= 0 ? 0 : Math.Max(price, MinChargePaise);
}
