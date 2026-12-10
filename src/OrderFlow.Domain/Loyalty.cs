namespace OrderFlow.Domain;

/// <summary>Parameters of the loyalty policy (kit/LOYALTY_POLICY.md).</summary>
public sealed class LoyaltyRules
{
    public decimal PointsStep { get; init; } = 10m;
    public int VipMultiplier { get; init; } = 2;
    public int MaxPoints { get; init; } = 500;
}

/// <summary>The loyalty points a quote earns (release 1.4).</summary>
public static class Loyalty
{
    public static int PointsFor(Quote quote, CustomerTier tier, bool promoApplied, LoyaltyRules rules)
    {
        int points = (int)Math.Floor(quote.Net / rules.PointsStep);
        if (tier == CustomerTier.VIP)
            points *= rules.VipMultiplier;
        return points;
    }
}
