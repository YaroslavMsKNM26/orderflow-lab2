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

    [Theory]
    [InlineData(1080.00, 108)] // 1080.00 / 10.00 = 108 full steps
    [InlineData(19.99, 1)]     // one full step; the remainder 9.99 earns nothing
    [InlineData(1085.50, 108)] // 108 full steps; the remainder 5.50 earns nothing
    public void Every_full_step_of_net_earns_a_point_and_the_remainder_earns_nothing(decimal net, int expected)
    {
        int points = Loyalty.PointsFor(QuoteWithNet(net), CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(expected);
    }

    [Fact]
    public void Less_than_one_step_earns_nothing()
    {
        int points = Loyalty.PointsFor(QuoteWithNet(9.99m), CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(0, "9.99 is less than one step of 10.00");
    }

    [Fact]
    public void A_VIP_earns_twice_the_points()
    {
        int points = Loyalty.PointsFor(QuoteWithNet(1080.00m), CustomerTier.VIP, promoApplied: false, Policy.Loyalty);

        points.Should().Be(216, "108 full steps × the VIP multiplier 2");
    }

    [Fact]
    public void An_order_on_which_the_promo_code_counted_earns_no_points()
    {
        int points = Loyalty.PointsFor(QuoteWithNet(1020.00m), CustomerTier.Regular, promoApplied: true, Policy.Loyalty);

        points.Should().Be(0, "one benefit at a time: the code earned its rate (Example 1 of the quote policy)");
    }

    [Fact]
    public void One_order_earns_at_most_500_points()
    {
        int points = Loyalty.PointsFor(QuoteWithNet(6000.00m), CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(500, "600 full steps are capped at MaxPoints 500");
    }

    [Fact]
    public void The_cap_applies_after_the_VIP_multiplier()
    {
        int points = Loyalty.PointsFor(QuoteWithNet(4171.36m), CustomerTier.VIP, promoApplied: false, Policy.Loyalty);

        points.Should().Be(500, "417 full steps × 2 = 834, capped at 500 (Example 2 of the quote policy)");
    }

    [Fact]
    public void A_negative_net_amount_is_an_error_of_the_caller()
    {
        var act = () => Loyalty.PointsFor(QuoteWithNet(-0.01m), CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quote");
    }

    [Fact]
    public void A_stapler_at_12_90_earns_one_point()
    {
        int points = Loyalty.PointsFor(QuoteWithNet(12.90m), CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(1, "the policy example: one full step; the remainder 2.90 earns nothing");
    }
}
