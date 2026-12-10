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
    /// <summary>The points a quote earns: L1 full steps of the net, L2 × VipMultiplier for a VIP, L3 none when the promo code
    /// counted, L4 at most MaxPoints after the multiplier, L5 none for the empty quote.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The net amount of the quote is negative (L5: an error of the caller).</exception>
    public static int PointsFor(Quote quote, CustomerTier tier, bool promoApplied, LoyaltyRules rules)
    {
        if (quote.Net < 0m)
            throw new ArgumentOutOfRangeException(nameof(quote), quote.Net, "The net amount of a quote is never negative.");
        if (promoApplied)
            return 0;
        int points = FullSteps(quote.Net, rules.PointsStep) * MultiplierFor(tier, rules);
        return Math.Min(points, rules.MaxPoints);
    }

    /// <summary>L2: a VIP earns VipMultiplier times the points.</summary>
    private static int MultiplierFor(CustomerTier tier, LoyaltyRules rules) => tier == CustomerTier.VIP ? rules.VipMultiplier : 1;

    /// <summary>L1: one point for every full step of the net amount; the remainder earns nothing.</summary>
    private static int FullSteps(decimal net, decimal step) => (int)Math.Floor(net / step);
}
