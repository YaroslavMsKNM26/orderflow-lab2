using OrderFlow.Domain;

namespace OrderFlow.Quote.SuiteB;

// Suite B over the quote engine. Written by a colleague in the last hour before a release, "to have the engine
// covered". Every test is green on release 1.4 as shipped, and the coverage report of the engine is almost all green.

public class SuiteB_TrivialTests
{
    private static readonly QuoteRules Rules = new();

    private static List<OrderLine> Lines(params (string Name, decimal Price, int Quantity)[] lines) =>
        lines.Select(l => new OrderLine { ProductName = l.Name, UnitPrice = l.Price, Quantity = l.Quantity }).ToList();

    private static readonly List<OrderLine> Example1 =
        Lines(("Standing desk", 499.00m, 2), ("Office chair", 189.00m, 1), ("Stapler", 12.90m, 1), ("Paper clip", 0.10m, 1));

    [Fact]
    public void The_rules_have_the_home_market_defaults()
    {
        var rules = new QuoteRules();

        rules.VolumeThreshold.Should().Be(1000m);
        rules.LargeOrderThreshold.Should().Be(5000m);
        rules.ParcelSize.Should().Be(20);
        rules.MaxQuantity.Should().Be(100);
    }

    [Fact]
    public void Two_quotes_with_the_same_amounts_are_equal()
    {
        var a = new OrderFlow.Domain.Quote(1200m, 180m, 1020m, 1, 50m, 214m, 1284m);
        var b = new OrderFlow.Domain.Quote(1200m, 180m, 1020m, 1, 50m, 214m, 1284m);

        a.Should().Be(b);
    }

    [Fact]
    public void The_empty_quote_has_a_total_of_zero()
    {
        OrderFlow.Domain.Quote quote = Quoting.Calculate(new List<OrderLine>(), CustomerTier.Regular, null, false, Rules);

        quote.Total.Should().Be(0m);
    }

    [Fact]
    public void The_total_is_the_net_amount_plus_shipping_plus_VAT()
    {
        OrderFlow.Domain.Quote quote = Quoting.Calculate(Example1, CustomerTier.Regular, "WELCOME", isFirstOrder: true, Rules);

        quote.Total.Should().Be(quote.Net + quote.Shipping + quote.Vat);
    }

    [Fact]
    public void The_examples_of_the_policy_compute_without_an_error()
    {
        Quoting.Calculate(Example1, CustomerTier.Regular, "WELCOME", isFirstOrder: true, Rules);
        Quoting.Calculate(Lines(("Desk lamp", 89.90m, 58)), CustomerTier.VIP, null, isFirstOrder: false, Rules);
    }

    [Fact]
    public void A_large_order_earns_some_discount()
    {
        OrderFlow.Domain.Quote quote = Quoting.Calculate(Lines(("Desk lamp", 89.90m, 58)), CustomerTier.VIP, null, false, Rules);

        quote.Discount.Should().BePositive();
        quote.Shipping.Should().BeGreaterThanOrEqualTo(0m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(20)]
    [InlineData(21)]
    [InlineData(1000)]
    public void Parcels_are_never_negative(int quantity)
    {
        int parcels = Quoting.Parcels(quantity, Rules);

        parcels.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public void A_bad_quantity_throws_something()
    {
        Action act = () => Quoting.Calculate(Lines(("Stapler", 12.90m, 0)), CustomerTier.Regular, null, false, Rules);

        act.Should().Throw<Exception>();
    }
}
