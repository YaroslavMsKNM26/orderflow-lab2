using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>The policy parameters of the variant (default 11): quote policy M, P, F (Laboratory Work 4) and loyalty S, V, C (Laboratory Work 5).</summary>
public static class Policy
{
    public static int Number =>
        int.TryParse(Environment.GetEnvironmentVariable("ORDERFLOW_VARIANT"), out var n) && n is >= 1 and <= 30 ? n : 11;

    /// <summary>Quote policy of variant 11: promo minimum M = 100.00, parcel size P = 25, free shipping over F = 2,000.00.</summary>
    public static QuoteRules Rules => new() { PromoMinimum = 100m, ParcelSize = 25, FreeShippingThreshold = 2000m };

    public static LoyaltyRules Loyalty => LoyaltyFor(Number);

    public static LoyaltyRules LoyaltyFor(int n) => new()
    {
        PointsStep = new[] { 10m, 20m, 25m, 40m, 50m }[(n - 1) % 5],
        VipMultiplier = new[] { 2, 3 }[(n - 1) % 2],
        MaxPoints = new[] { 300, 500, 1000 }[(n - 1) % 3],
    };
}
