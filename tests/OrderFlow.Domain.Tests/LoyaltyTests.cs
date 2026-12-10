using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>Loyalty points (kit/LOYALTY_POLICY.md) with the parameters of variant 11: S = 10.00, V = 2, C = 500.</summary>
public class LoyaltyTests
{
    private static Quote QuoteWithNet(decimal net) => new(net, 0m, net, 1, 0m, 0m, net);

    [Fact]
    public void The_empty_quote_earns_no_points()
    {
        int points = Loyalty.PointsFor(default, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(0);
    }

    [Fact]
    public void One_full_step_of_net_earns_one_point()
    {
        int points = Loyalty.PointsFor(QuoteWithNet(10.00m), CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(1, "a net amount of 10.00 is one full step of 10.00");
    }
}
