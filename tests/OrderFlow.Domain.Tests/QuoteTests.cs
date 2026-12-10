using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>Tests derived from kit/QUOTE_POLICY.md with the parameters of variant 11 (see Policy).</summary>
public class QuoteTests
{
    private static OrderLine Line(string product, decimal unitPrice, int quantity) =>
        new() { ProductName = product, UnitPrice = unitPrice, Quantity = quantity };

    private static Quote QuoteFor(IReadOnlyCollection<OrderLine> lines, CustomerTier tier = CustomerTier.Regular,
        string? promoCode = null, bool isFirstOrder = false) =>
        Quoting.Calculate(lines, tier, promoCode!, isFirstOrder, Policy.Rules);

    // ---------- Rule 1: lines ----------

    [Fact] // T1
    public void An_order_without_lines_has_an_empty_quote()
    {
        var quote = QuoteFor(new List<OrderLine>());

        quote.Should().BeEquivalentTo(new Quote(0m, 0m, 0m, 0, 0m, 0m, 0m), o => o.ComparingByMembers<Quote>(), "an order without lines has every amount zero and no parcels");
    }

    [Theory]
    [InlineData(0)]   // T2: just below the smallest quantity
    [InlineData(101)] // T5: just above MaxQuantity
    [InlineData(-1)]  // T6: an exterior point of the class "below 1"
    public void A_line_with_a_quantity_outside_1_to_100_is_refused_naming_the_product(int quantity)
    {
        var lines = new List<OrderLine> { Line("Stapler", 12.90m, quantity) };

        var act = () => QuoteFor(lines);

        act.Should().Throw<DomainException>().WithMessage("*Stapler*", "the message names the product of the invalid line");
    }

    [Fact] // T7
    public void One_invalid_line_makes_the_whole_quote_invalid()
    {
        var lines = new List<OrderLine> { Line("Stapler", 12.90m, 2), Line("Desk lamp", 45.00m, 0) };

        var act = () => QuoteFor(lines);

        act.Should().Throw<DomainException>().WithMessage("*Desk lamp*");
    }

    [Fact] // T3
    public void A_quantity_of_1_is_accepted()
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Stapler", 12.90m, 1) });

        // 12.90 net, one parcel 50.00, VAT 20 % of 62.90 = 12.58, total 75.48
        quote.Should().BeEquivalentTo(new Quote(12.90m, 0m, 12.90m, 1, 50m, 12.58m, 75.48m), o => o.ComparingByMembers<Quote>());
    }

    [Fact] // T4
    public void A_quantity_of_100_is_accepted()
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Stapler", 12.90m, 100) });

        // 1290.00 − 10 % = 1161.00; 100 items / 25 = 4 parcels × 50 = 200.00; VAT 20 % of 1361.00 = 272.20
        quote.Should().BeEquivalentTo(new Quote(1290.00m, 129.00m, 1161.00m, 4, 200m, 272.20m, 1633.20m), o => o.ComparingByMembers<Quote>());
    }

    // ---------- Rule 2: subtotal ----------

    [Fact] // T8
    public void The_subtotal_is_the_sum_of_price_times_quantity_over_the_lines()
    {
        var quote = QuoteFor(Example1Lines());

        quote.Subtotal.Should().Be(1200.00m, "998.00 + 189.00 + 12.90 + 0.10");
    }

    // ---------- Rule 3: volume discount ----------

    [Theory]
    [InlineData(500.00, CustomerTier.Regular, 0.00)]  // T17 interior: no band
    [InlineData(1000.00, CustomerTier.Regular, 0.00)] // T9  on the volume threshold: not over it
    [InlineData(1000.01, CustomerTier.Regular, 0.10)] // T10 just over it
    [InlineData(5000.00, CustomerTier.Regular, 0.10)] // T11 on the large-order threshold
    [InlineData(5000.01, CustomerTier.Regular, 0.15)] // T12 just over it
    [InlineData(500.00, CustomerTier.VIP, 0.00)]      // T18 a VIP with no band rate earns nothing
    [InlineData(1000.00, CustomerTier.VIP, 0.00)]     // T13
    [InlineData(1000.01, CustomerTier.VIP, 0.15)]     // T14 10 % + 5 points
    [InlineData(5000.00, CustomerTier.VIP, 0.15)]     // T15
    [InlineData(5000.01, CustomerTier.VIP, 0.20)]     // T16 15 % + 5 points
    public void The_volume_rate_depends_on_the_band_of_the_subtotal_and_the_tier(decimal subtotal, CustomerTier tier, decimal expected)
    {
        var rate = Quoting.VolumeRate(subtotal, tier, Policy.Rules);

        rate.Should().Be(expected);
    }

    // ---------- Rule 4: promo code ----------

    public static TheoryData<string?, decimal, bool, CustomerTier, bool> PromoCases()
    {
        var m = Policy.Rules.PromoMinimum;
        return new()
        {
            { "WELCOME", m, true, CustomerTier.Regular, true },            // T19 exactly the minimum qualifies
            { "WELCOME", m - 0.01m, true, CustomerTier.Regular, false },   // T20 one cent below the minimum
            { "welcome", m, true, CustomerTier.Regular, true },            // T21 letter case does not matter
            { " WELCOME ", m, true, CustomerTier.Regular, true },          // T22 spaces around do not matter
            { "WELCOM", m, true, CustomerTier.Regular, false },            // T23 another code
            { null, m, true, CustomerTier.Regular, false },                // T24 no code
            { "", m, true, CustomerTier.Regular, false },                  // T25 an empty code
            { "WELCOME", m, false, CustomerTier.Regular, false },          // T26 not a first order, Regular
            { "WELCOME", m, false, CustomerTier.VIP, true },               // T27 not a first order, VIP
            { "WELCOME", m, true, CustomerTier.VIP, true },                // T28 first order and VIP
            { "WEL COME", m, true, CustomerTier.Regular, false },          // E2 a space inside the code
        };
    }

    [Theory]
    [MemberData(nameof(PromoCases))]
    public void The_promo_code_counts_when_it_matches_the_subtotal_reaches_the_minimum_and_the_order_is_first_or_VIP(
        string? code, decimal subtotal, bool isFirstOrder, CustomerTier tier, bool expected)
    {
        var applies = Quoting.PromoApplies(code!, subtotal, isFirstOrder, tier, Policy.Rules);

        applies.Should().Be(expected);
    }

    [Theory] // rewritten from suite A (The_private_code_matcher_ignores_case_and_surrounding_spaces) as a result test
    [InlineData("welcome")]
    [InlineData(" WELCOME ")]
    [InlineData("Welcome")]
    public void The_promo_code_counts_whatever_its_letter_case_and_surrounding_spaces(string code)
    {
        // 150.00 lies inside the class "at least M", away from the boundary, so only the code decides
        var applies = Quoting.PromoApplies(code, 150.00m, isFirstOrder: true, CustomerTier.Regular, Policy.Rules);

        applies.Should().BeTrue("letter case and spaces around the code do not matter");
    }

    [Fact] // T29
    public void A_regular_first_order_of_1200_with_the_code_earns_15_percent()
    {
        var quote = QuoteFor(Example1Lines(), CustomerTier.Regular, "WELCOME", isFirstOrder: true);

        quote.Should().BeEquivalentTo(new Quote(1200.00m, 180.00m, 1020.00m, 1, 50m, 214.00m, 1284.00m), o => o.ComparingByMembers<Quote>(), "the policy's Example 1: 10 % + 5 %");
    }

    // ---------- Rule 5: rounding of the discount ----------

    [Theory]
    [InlineData(1000.05, null, 100.01)]      // T30 10 % of 1000.05 = 100.005: half a cent rounds up
    [InlineData(1000.03, "WELCOME", 150.00)] // T31 15 % of 1000.03 = 150.0045: less than half a cent rounds down
    [InlineData(1000.06, null, 100.01)]      // T32 10 % of 1000.06 = 100.006: more than half a cent rounds up
    public void The_discount_is_rounded_to_the_cent_half_a_cent_up(decimal unitPrice, string? promoCode, decimal expectedDiscount)
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Goods", unitPrice, 1) }, CustomerTier.Regular, promoCode, isFirstOrder: true);

        quote.Discount.Should().Be(expectedDiscount);
    }

    // ---------- Rule 6: parcels ----------

    public static TheoryData<int, int> ParcelCases()
    {
        var p = Policy.Rules.ParcelSize;
        return new()
        {
            { 0, 0 },         // T38 no items
            { 1, 1 },         // T33 one started parcel
            { p, 1 },         // T34 exactly a full parcel
            { p + 1, 2 },     // T35 one item more starts a second parcel
            { 2 * p, 2 },     // T36
            { 2 * p + 1, 3 }, // T37
        };
    }

    [Theory]
    [MemberData(nameof(ParcelCases))]
    public void Every_started_parcel_counts(int items, int expectedParcels)
    {
        var parcels = Quoting.Parcels(items, Policy.Rules);

        parcels.Should().Be(expectedParcels);
    }

    [Fact] // T45
    public void Parcels_count_the_items_of_all_lines_together()
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Notebook", 10m, 20), Line("Pencil", 10m, 6) });

        // 26 items → 2 parcels → 100.00 shipping; VAT 20 % of 360.00 = 72.00
        quote.Should().BeEquivalentTo(new Quote(260m, 0m, 260m, 2, 100m, 72.00m, 432.00m), o => o.ComparingByMembers<Quote>());
    }

    [Fact] // E3
    public void MaxQuantity_limits_a_line_not_the_order()
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Paper clip", 0.10m, 100), Line("Rubber band", 0.20m, 100) });

        // 200 items → 8 parcels × 50 = 400.00; VAT 20 % of 430.00 = 86.00
        quote.Should().BeEquivalentTo(new Quote(30.00m, 0m, 30.00m, 8, 400m, 86.00m, 516.00m), o => o.ComparingByMembers<Quote>());
    }

    // ---------- Rule 7: shipping ----------

    public static TheoryData<decimal, int, decimal> ShippingCases()
    {
        var f = Policy.Rules.FreeShippingThreshold;
        return new()
        {
            { f, 2, 100m },        // T39 a net of exactly F still pays for both parcels
            { f + 0.01m, 2, 0m },  // T40 one cent over F is free
        };
    }

    [Theory]
    [MemberData(nameof(ShippingCases))]
    public void Shipping_is_50_per_parcel_unless_the_net_is_over_the_threshold(decimal net, int parcels, decimal expected)
    {
        var shipping = Quoting.ShippingFor(net, parcels, Policy.Rules);

        shipping.Should().Be(expected);
    }

    [Fact] // T41
    public void A_net_of_exactly_2000_pays_shipping()
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Goods", 2222.22m, 1) });

        // 2222.22 − 10 % (222.222 → 222.22) = 2000.00 net, not over 2000.00
        quote.Should().BeEquivalentTo(new Quote(2222.22m, 222.22m, 2000.00m, 1, 50m, 410.00m, 2460.00m), o => o.ComparingByMembers<Quote>());
    }

    [Fact] // T42
    public void A_net_of_2000_01_ships_free()
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Goods", 2222.23m, 1) });

        // 2222.23 − 222.22 = 2000.01 net, over 2000.00
        quote.Should().BeEquivalentTo(new Quote(2222.23m, 222.22m, 2000.01m, 1, 0m, 400.00m, 2400.01m), o => o.ComparingByMembers<Quote>());
    }

    // ---------- Rule 8: VAT and total ----------

    [Fact] // T43
    public void VAT_is_20_percent_of_net_plus_shipping_and_the_total_adds_all_three()
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Stapler", 12.90m, 1) });

        quote.Vat.Should().Be(12.58m, "20 % of 12.90 + 50.00 = 62.90 is 12.58");
        quote.Total.Should().Be(75.48m, "12.90 + 50.00 + 12.58");
    }

    [Fact] // T44
    public void A_VIP_order_of_58_desk_lamps_ships_free_in_three_parcels()
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Desk lamp", 89.90m, 58) }, CustomerTier.VIP);

        // the policy's Example 2 with P = 25: 58 items → 3 parcels; net 4171.36 is over 2000
        quote.Should().BeEquivalentTo(new Quote(5214.20m, 1042.84m, 4171.36m, 3, 0m, 834.27m, 5005.63m), o => o.ComparingByMembers<Quote>());
    }

    // ---------- Coverage ----------

    [Fact] // C1: found by coverage; the policy says nothing about a missing list of lines
    public void A_missing_list_of_lines_is_a_programming_error()
    {
        var act = () => Quoting.Calculate(null!, CustomerTier.Regular, null, false, Policy.Rules);

        act.Should().Throw<ArgumentNullException>().WithParameterName("lines");
    }

    // ---------- Experience ----------

    [Fact] // E1
    public void A_negative_unit_price_is_refused()
    {
        var lines = new List<OrderLine> { Line("Stapler", -1.00m, 1) };

        var act = () => QuoteFor(lines);

        act.Should().Throw<DomainException>("catalogue prices are never negative").WithMessage("*Stapler*");
    }

    [Fact] // M1: found by mutation testing; 0.00 is the point on the boundary of "never negative"
    public void A_free_item_with_a_unit_price_of_zero_is_accepted()
    {
        var quote = QuoteFor(new List<OrderLine> { Line("Sample", 0.00m, 1) });

        // nothing to pay for the goods, but the parcel still ships: 50.00 + VAT 10.00
        quote.Should().BeEquivalentTo(new Quote(0m, 0m, 0m, 1, 50m, 10.00m, 60.00m), o => o.ComparingByMembers<Quote>());
    }

    private static List<OrderLine> Example1Lines() => new()
    {
        Line("Standing desk", 499.00m, 2),
        Line("Office chair", 189.00m, 1),
        Line("Stapler", 12.90m, 1),
        Line("Paper clip", 0.10m, 1),
    };
}
