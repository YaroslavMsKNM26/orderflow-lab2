using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public class PricingTests
{
    /// <summary>A fresh four-line order, subtotal 1,200.00: 2 × 499.00 + 189.00 + 12.90 + 0.10.</summary>
    private static List<OrderLine> StandardOrder() => new()
    {
        new OrderLine { ProductName = "Standing desk", UnitPrice = 499.00m, Quantity = 2 },
        new OrderLine { ProductName = "Office chair", UnitPrice = 189.00m, Quantity = 1 },
        new OrderLine { ProductName = "Stapler", UnitPrice = 12.90m, Quantity = 1 },
        new OrderLine { ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = 1 },
    };

    /// <summary>A one-line order whose subtotal is exactly <paramref name="subtotal"/>.</summary>
    private static List<OrderLine> OrderOf(decimal subtotal) => new()
    {
        new OrderLine { ProductName = "Goods", UnitPrice = subtotal, Quantity = 1 },
    };

    // Rate by tier and subtotal: the threshold itself and the smallest amount over it, in cents.
    [Theory]
    [InlineData(999.99, CustomerTier.Regular, 0.00)]
    [InlineData(1000.00, CustomerTier.Regular, 0.00)]
    [InlineData(1000.01, CustomerTier.Regular, 0.10)]
    [InlineData(1200.00, CustomerTier.Regular, 0.10)]
    [InlineData(999.99, CustomerTier.VIP, 0.00)]
    [InlineData(1000.00, CustomerTier.VIP, 0.00)]
    [InlineData(1000.01, CustomerTier.VIP, 0.15)]
    [InlineData(1200.00, CustomerTier.VIP, 0.15)]
    public void The_discount_rate_depends_on_the_tier_and_on_a_subtotal_over_1000(decimal subtotal, CustomerTier tier, decimal expectedRate)
    {
        var rate = Pricing.DiscountRate(subtotal, tier, promoApplies: false, new PricingRules());

        rate.Should().Be(expectedRate, "the rate applies only to a subtotal strictly over 1000.00");
    }

    [Fact]
    public void A_VIP_customer_with_the_promo_code_gets_a_20_percent_rate_over_the_threshold()
    {
        var rate = Pricing.DiscountRate(1200m, CustomerTier.VIP, promoApplies: true, new PricingRules());

        rate.Should().Be(0.20m, "the VIP rate 0.15 and the promo rate 0.05 add up");
    }

    // Shipping by amount: the free-shipping threshold itself and the smallest amount over it.
    [Theory]
    [InlineData(0.00, 0)]
    [InlineData(100.00, 50)]
    [InlineData(1500.00, 50)]
    [InlineData(2000.00, 50)]
    [InlineData(2000.01, 0)]
    [InlineData(2500.00, 0)]
    public void Shipping_costs_50_up_to_2000_and_is_free_over_it(decimal amount, decimal expectedShipping)
    {
        var shipping = Pricing.ShippingFor(amount, new PricingRules());

        shipping.Should().Be(expectedShipping, "shipping is a flat 50 and free only over 2000.00");
    }

    // Whole orders: the lines are objects, so they come from a static member rather than [InlineData].
    public static TheoryData<string, List<OrderLine>, CustomerTier, bool, OrderTotals> Orders => new()
    {
        { "regular, 1200.00", StandardOrder(), CustomerTier.Regular, false,
          new OrderTotals(1200.00m, 120.00m, 50m, 1080.00m, 226.00m, 1356.00m) },
        { "VIP, 1200.00", StandardOrder(), CustomerTier.VIP, false,
          new OrderTotals(1200.00m, 180.00m, 50m, 1020.00m, 214.00m, 1284.00m) },
        { "VIP with promo, 1200.00", StandardOrder(), CustomerTier.VIP, true,
          new OrderTotals(1200.00m, 240.00m, 50m, 960.00m, 202.00m, 1212.00m) },
        { "regular, exactly 1000.00", OrderOf(1000.00m), CustomerTier.Regular, false,
          new OrderTotals(1000.00m, 0m, 50m, 1000.00m, 210.00m, 1260.00m) },
        { "regular, 1000.01", OrderOf(1000.01m), CustomerTier.Regular, false,
          new OrderTotals(1000.01m, 100.00m, 50m, 900.01m, 190.00m, 1140.01m) },
    };

    [Theory]
    [MemberData(nameof(Orders))]
    public void An_order_costs_its_subtotal_less_the_discount_plus_shipping_and_VAT(
        string order, List<OrderLine> lines, CustomerTier tier, bool promo, OrderTotals expected)
    {
        _ = order; // the order's name shows in the test name when the row fails

        var totals = Pricing.Calculate(lines, tier, promo, new PricingRules());

        totals.Should().BeEquivalentTo(expected, o => o.ComparingByMembers<OrderTotals>(), "net = subtotal − discount, VAT = 20 % of net + shipping, total = net + shipping + VAT");
    }

    [Fact]
    public void Adding_a_paper_clip_adds_ten_cents_to_the_subtotal()
    {
        var lines = StandardOrder();
        lines.Add(new OrderLine { ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = 1 });

        var subtotal = Pricing.Subtotal(lines);

        subtotal.Should().Be(1200.10m, "the added paper clip costs 0.10");
    }
}

public class PromoUnderTheThresholdTests
{
    // R2: under the threshold the promo code alone gives 5 %, the same for Regular and VIP.
    [Theory]
    [InlineData(500.00, CustomerTier.Regular, 25.00)]  // 500.00 × 0.05 = 25.00
    [InlineData(500.00, CustomerTier.VIP, 25.00)]      // 500.00 × 0.05 = 25.00, no VIP rate under the threshold
    [InlineData(1000.00, CustomerTier.Regular, 50.00)] // 1000.00 is not over the threshold: 1000.00 × 0.05 = 50.00
    [InlineData(1000.00, CustomerTier.VIP, 50.00)]     // the same for VIP
    public void Under_the_threshold_the_promo_code_alone_gives_5_percent_to_any_tier(decimal subtotal, CustomerTier tier, decimal expectedDiscount)
    {
        var lines = new List<OrderLine> { new() { ProductName = "Goods", UnitPrice = subtotal, Quantity = 1 } };

        var totals = Pricing.Calculate(lines, tier, promoApplies: true, new PricingRules());

        totals.Discount.Should().Be(expectedDiscount, "under the threshold only the 0.05 promo rate applies, whatever the tier");
    }

    [Theory]
    [InlineData(CustomerTier.Regular)]
    [InlineData(CustomerTier.VIP)]
    public void Under_the_threshold_the_promo_rate_is_5_percent_for_any_tier(CustomerTier tier)
    {
        var rate = Pricing.DiscountRate(500m, tier, promoApplies: true, new PricingRules());

        rate.Should().Be(0.05m, "500.00 is under the 1000.00 threshold, so no tier rate is added to the promo rate");
    }
}

public class EmptyOrderTests
{
    // R4: an order without lines costs nothing: no subtotal, no discount, no shipping, no VAT, no total.
    [Fact]
    public void An_order_without_lines_has_all_totals_zero()
    {
        var noLines = new List<OrderLine>();

        var totals = Pricing.Calculate(noLines, CustomerTier.Regular, promoApplies: false, new PricingRules());

        totals.Should().BeEquivalentTo(new OrderTotals(0m, 0m, 0m, 0m, 0m, 0m),
            o => o.ComparingByMembers<OrderTotals>(), "shipping is 0 for a non-positive amount, so nothing is charged");
    }

    [Fact]
    public void An_order_without_lines_stays_at_zero_for_a_VIP_with_the_promo_code()
    {
        var noLines = new List<OrderLine>();

        var totals = Pricing.Calculate(noLines, CustomerTier.VIP, promoApplies: true, new PricingRules());

        totals.Should().BeEquivalentTo(new OrderTotals(0m, 0m, 0m, 0m, 0m, 0m),
            o => o.ComparingByMembers<OrderTotals>(), "0.05 of a 0.00 subtotal is 0.00 and shipping on 0.00 is 0");
    }
}
