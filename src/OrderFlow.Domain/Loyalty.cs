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
        if (quote.Net < 0m)
            throw new ArgumentOutOfRangeException(nameof(quote), quote.Net, "The net amount of a quote is never negative.");
        if (promoApplied)
            return 0;
        int points = FullSteps(quote.Net, rules.PointsStep);
        if (tier == CustomerTier.VIP)
            points *= rules.VipMultiplier;
        return Math.Min(points, rules.MaxPoints);
    }

    /// <summary>L1: one point for every full step of the net amount; the remainder earns nothing.</summary>
    private static int FullSteps(decimal net, decimal step) => (int)Math.Floor(net / step);
}
