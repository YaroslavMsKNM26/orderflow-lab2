using OrderFlow.Domain;

namespace OrderFlow.Dispatch.Tests;

/// <summary>Rules D2–D6 of kit/DISPATCH_POLICY.md, variant 11: cut-off H = 12:00 UTC, express over E = 2,500.00, X = 2 extra days abroad.
/// The week of the tests: Monday 7 – Sunday 13 December 2026.</summary>
public class DispatchingTests
{
    private static readonly DateTime Monday = new(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);
    private static DateOnly Day(int december) => new(2026, 12, december);

    // ---------- D2 parcels ----------

    [Theory]
    [InlineData(19, 1)]
    [InlineData(20, 1)] // a full parcel
    [InlineData(21, 2)] // one item more starts a second
    [InlineData(40, 2)]
    [InlineData(41, 3)]
    public void Every_started_parcel_of_20_items_counts(int items, int parcels)
    {
        Dispatching.Parcels(items, Policy.Rules).Should().Be(parcels);
    }

    // ---------- D3 service level ----------

    [Theory]
    [InlineData(CustomerTier.Regular, 2500.00, "standard")] // on E: not over it
    [InlineData(CustomerTier.Regular, 2500.01, "express")]  // one cent over E
    [InlineData(CustomerTier.VIP, 0.00, "express")]         // a VIP travels express at any total
    [InlineData(CustomerTier.VIP, 100.00, "express")]
    public void A_VIP_or_an_invoice_over_2500_travels_express(CustomerTier tier, decimal invoiceTotal, string service)
    {
        Dispatching.ServiceLevel(tier, invoiceTotal, Policy.Rules).Should().Be(service);
    }

    // ---------- D4 collection ----------

    public static TheoryData<DateTime, DateOnly> CollectionCases() => new()
    {
        { Monday.AddHours(11).AddMinutes(59).AddSeconds(59), Day(7) }, // Monday 11:59:59, before the cut-off: the same day
        { Monday.AddHours(12), Day(8) },                               // Monday 12:00:00, at the cut-off: Tuesday
        { Monday.AddDays(4).AddHours(12), Day(14) },                   // Friday 12:00: the next Monday
        { Monday.AddDays(5).AddHours(9), Day(14) },                    // Saturday morning: Monday
        { Monday.AddDays(6).AddHours(9), Day(14) },                    // Sunday morning: Monday
    };

    [Theory]
    [MemberData(nameof(CollectionCases))]
    public void The_carrier_collects_on_business_days_at_12_00_UTC(DateTime dispatchedAtUtc, DateOnly collectionDay)
    {
        Dispatching.CollectionDay(dispatchedAtUtc, Policy.Rules).Should().Be(collectionDay);
    }

    // ---------- D5 transit ----------

    [Theory]
    [InlineData("standard", false, 2)]
    [InlineData("express", false, 1)]
    [InlineData("standard", true, 4)] // 2 + X = 2
    [InlineData("express", true, 3)]  // 1 + X = 2
    public void Transit_is_2_days_standard_1_express_and_2_more_abroad(string service, bool international, int days)
    {
        Dispatching.TransitDays(service, international, Policy.Rules).Should().Be(days);
    }

    // ---------- D6 business days ----------

    [Fact]
    public void Two_business_days_after_a_Friday_is_the_Tuesday()
    {
        BusinessDays.Add(Day(11), 2).Should().Be(Day(15), "Saturday and Sunday are not business days");
    }

    // ---------- the whole plan ----------

    private static Order OrderOf(CustomerTier tier, string country, decimal invoiceTotal, params int[] quantities)
    {
        var order = new Order
        {
            Id = 1, Number = "OF-20261207-10000011", Status = OrderStatus.Paid,
            Customer = new Customer { Id = 2, Name = "Bob Melnyk", Tier = tier, Country = country, Address = "Svobody Ave 10", City = "Lviv" },
            Invoice = new Invoice { Total = invoiceTotal },
        };
        foreach (var q in quantities)
            order.Lines.Add(new OrderLine { ProductName = "Stapler", UnitPrice = 12.90m, Quantity = q });
        return order;
    }

    [Fact]
    public void A_regular_order_of_21_items_before_the_cut_off_on_Monday_arrives_on_Wednesday()
    {
        var order = OrderOf(CustomerTier.Regular, "Ukraine", 400.00m, 20, 1);

        var plan = Dispatching.Plan(order, Monday.AddHours(10), Policy.Rules);

        plan.Should().Be(new DispatchPlan(2, "standard", Day(7), Day(9)));
    }

    [Fact]
    public void A_VIP_order_at_the_cut_off_on_Monday_is_collected_Tuesday_and_arrives_Wednesday()
    {
        var order = OrderOf(CustomerTier.VIP, "Ukraine", 400.00m, 5);

        var plan = Dispatching.Plan(order, Monday.AddHours(12), Policy.Rules);

        plan.Should().Be(new DispatchPlan(1, "express", Day(8), Day(9)));
    }

    [Fact]
    public void A_standard_order_abroad_on_Monday_morning_arrives_on_Friday()
    {
        var order = OrderOf(CustomerTier.Regular, "Poland", 400.00m, 3);

        var plan = Dispatching.Plan(order, Monday.AddHours(9), Policy.Rules);

        plan.Should().Be(new DispatchPlan(1, "standard", Day(7), Day(11)), "collected Monday, 2 + 2 business days");
    }
}
