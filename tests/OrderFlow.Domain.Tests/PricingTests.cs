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

    [Fact]
    public void A_regular_customer_gets_10_percent_off_an_order_of_1200()
    {
        var sut = StandardOrder();

        var totals = Pricing.Calculate(sut, CustomerTier.Regular, promoApplies: false, new PricingRules());

        Assert.Equal(120.00m, totals.Discount);
        Assert.Equal(1080.00m, totals.Net);
    }

    [Fact]
    public void A_VIP_customer_gets_15_percent_off_an_order_of_1200()
    {
        var sut = StandardOrder();

        var totals = Pricing.Calculate(sut, CustomerTier.VIP, promoApplies: false, new PricingRules());

        Assert.Equal(180.00m, totals.Discount);
        Assert.Equal(1020.00m, totals.Net);
    }

    [Fact]
    public void A_VIP_customer_with_the_promo_code_gets_20_percent_off_an_order_of_1200()
    {
        var sut = StandardOrder();

        var totals = Pricing.Calculate(sut, CustomerTier.VIP, promoApplies: true, new PricingRules());

        Assert.Equal(240.00m, totals.Discount);
        Assert.Equal(960.00m, totals.Net);
    }

    [Fact]
    public void Shipping_costs_50_on_an_amount_of_100()
    {
        var shipping = Pricing.ShippingFor(100m, new PricingRules());

        Assert.Equal(50m, shipping);
    }

    [Fact]
    public void Shipping_costs_50_on_an_amount_of_1500()
    {
        var shipping = Pricing.ShippingFor(1500m, new PricingRules());

        Assert.Equal(50m, shipping);
    }

    [Fact]
    public void Shipping_is_free_on_an_amount_of_2500()
    {
        var shipping = Pricing.ShippingFor(2500m, new PricingRules());

        Assert.Equal(0m, shipping);
    }

    [Fact]
    public void Shipping_is_free_on_an_amount_of_3000()
    {
        var shipping = Pricing.ShippingFor(3000m, new PricingRules());

        Assert.Equal(0m, shipping);
    }

    [Fact]
    public void Adding_a_paper_clip_adds_ten_cents_to_the_subtotal()
    {
        var lines = StandardOrder();
        lines.Add(new OrderLine { ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = 1 });

        var subtotal = Pricing.Subtotal(lines);

        Assert.Equal(1200.10m, subtotal);
    }

    [Fact]
    public void A_VIP_customer_with_the_promo_code_gets_a_20_percent_rate_over_the_threshold()
    {
        var rate = Pricing.DiscountRate(1200m, CustomerTier.VIP, promoApplies: true, new PricingRules());

        Assert.Equal(0.20m, rate);
    }

    [Fact]
    public void A_regular_order_of_1200_costs_1356_with_shipping_and_VAT()
    {
        var sut = StandardOrder();

        var totals = Pricing.Calculate(sut, CustomerTier.Regular, promoApplies: false, new PricingRules());

        // 1200 − 120 discount = 1080 net; + 50 shipping; VAT 20 % of 1130 = 226; total 1356.
        Assert.Equal(new OrderTotals(Subtotal: 1200.00m, Discount: 120.00m, Shipping: 50m, Net: 1080.00m, Vat: 226.00m, Total: 1356.00m), totals);
    }
}
