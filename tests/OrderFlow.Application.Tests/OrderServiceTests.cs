using OrderFlow.Domain;

namespace OrderFlow.Application.Tests;

// The unit tests of OrderService (Laboratory Work 6). The store is an in-memory fake, the mail gateway a spy, the clock
// a fixed clock. The tests assert on state (the order, the stock, the invoice), on output (totals, the promo decision) and
// on the one interaction the outside world sees: the message to the customer.

public class OrderServiceTests
{
    private static readonly PricingRules Rules = new();
    private static readonly VariantOptions Variant = new();
    private static readonly DateTime T0 = new(2026, 3, 10, 9, 30, 0, DateTimeKind.Utc);

    /// <summary>The fixed moment the fake clock shows unless a test moves it.</summary>
    private static readonly DateTime Now = T0;

    private static (OrderService Sut, InMemoryStore Store, SpyEmailSender Mail, FixedClock Clock) Service()
    {
        var store = InMemoryStore.WithDemoData();
        var mail = new SpyEmailSender();
        var clock = new FixedClock(Now);
        return (new OrderService(store, mail, clock, Variant, Rules, new StockGate()), store, mail, clock);
    }

    // ---- creating ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Creating_an_order_stores_a_draft_with_its_lines()
    {
        var (sut, store, _, _) = Service();

        var order = await sut.CreateAsync(2, null, [(6, 1), (8, 2)], validateQuantity: true);

        store.Orders.Should().ContainSingle().Which.Should().BeSameAs(order);
        order.Status.Should().Be(OrderStatus.Draft);
        order.Lines.Select(l => (l.ProductName, l.Quantity)).Should().Equal(("Stapler", 1), ("Desk lamp", 2));
    }

    [Fact]
    public async Task The_same_product_twice_is_merged_into_one_line()
    {
        var (sut, _, _, _) = Service();

        var order = await sut.CreateAsync(2, null, [(6, 2), (6, 3)], validateQuantity: true);

        order.Lines.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public async Task An_order_for_a_customer_who_does_not_exist_is_refused()
    {
        var (sut, store, _, _) = Service();

        Func<Task> act = () => sut.CreateAsync(99, null, [(6, 1)], validateQuantity: true);

        await act.Should().ThrowAsync<NotFoundException>();
        store.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task The_promo_code_is_stored_in_capitals_without_surrounding_spaces()
    {
        var (sut, _, _, _) = Service();

        var order = await sut.CreateAsync(2, " welcome ", [(6, 1)], validateQuantity: true);

        order.PromoCode.Should().Be("WELCOME");
    }

    [Fact]
    public async Task A_new_order_is_numbered_from_the_date_and_time_with_two_more_digits()
    {
        var (sut, _, _, _) = Service();

        var order = await sut.CreateAsync(2, null, [(6, 1)], validateQuantity: true);

        order.Number.Should().MatchRegex(@"^OF-20260310-093000\d{2}$", "OF- + the date + - + the time + two digits, at the clock's T0");
        order.CreatedAtUtc.Should().Be(T0);
    }

    [Fact]
    public async Task Adding_a_line_to_a_placed_order_is_refused_and_the_order_keeps_its_lines()
    {
        var (sut, _, _, _) = Service();
        var order = await sut.CreateAsync(2, null, [(6, 1)], validateQuantity: true);
        await sut.PlaceAsync(order.Id);

        Func<Task> act = () => sut.AddLineAsync(order.Id, 8, 1, validateQuantity: true);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Lines can only be added to a draft order.");
        order.Lines.Should().ContainSingle().Which.ProductName.Should().Be("Stapler");
    }

    // ---- placing -----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Placing_an_order_reduces_the_stock_and_confirms_it_to_the_customer()
    {
        var (sut, store, mail, _) = Service();
        var order = await sut.CreateAsync(2, null, [(6, 2)], validateQuantity: true);

        await sut.PlaceAsync(order.Id);

        order.Status.Should().Be(OrderStatus.Placed);
        store.Product(6).Stock.Should().Be(38, "40 staplers less the 2 ordered");
        mail.ShouldHaveSentOneMessageTo("bob@example.com").AboutOrder(order.Number);
    }

    [Fact]
    public async Task Placing_an_order_for_more_than_the_stock_is_refused_and_nothing_changes()
    {
        var (sut, store, mail, _) = Service();
        var order = await sut.CreateAsync(2, null, [(7, 3)], validateQuantity: true);

        Func<Task> act = () => sut.PlaceAsync(order.Id);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Not enough stock for Laptop stand: 2 available.");
        order.Status.Should().Be(OrderStatus.Draft);
        store.Product(7).Stock.Should().Be(2);
        mail.ShouldHaveSentNothing();
    }

    [Fact]
    public async Task A_draft_can_still_be_placed_exactly_thirty_days_after_it_was_created()
    {
        var (sut, _, _, clock) = Service();
        var order = await sut.CreateAsync(2, null, [(6, 1)], validateQuantity: true);   // created at T0
        clock.UtcNow = T0.AddDays(30);

        await sut.PlaceAsync(order.Id);

        order.Status.Should().Be(OrderStatus.Placed, "a draft expires only after thirty days, not on the thirtieth");
    }

    [Fact]
    public async Task A_draft_expires_one_second_after_thirty_days()
    {
        var (sut, _, _, clock) = Service();
        var order = await sut.CreateAsync(2, null, [(6, 1)], validateQuantity: true);   // created at T0
        clock.UtcNow = T0.AddDays(30).AddSeconds(1);

        Func<Task> act = () => sut.PlaceAsync(order.Id);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*expired*");
        order.Status.Should().Be(OrderStatus.Draft);
    }

    // ---- paying, shipping, cancelling -------------------------------------------------------------------------------

    [Fact]
    public async Task Paying_a_first_order_with_the_code_issues_an_invoice_with_both_discounts()
    {
        var (sut, _, _, _) = Service();
        var order = await sut.CreateAsync(2, "WELCOME", [(12, 2), (10, 1), (6, 1), (1, 1)], validateQuantity: true);   // 1,200.00
        await sut.PlaceAsync(order.Id);

        await sut.PayAsync(order.Id);

        order.Status.Should().Be(OrderStatus.Paid);
        order.Invoice!.Discount.Should().Be(180.00m, "bob's first order: 10 % for the band and 5 % for the code");
        order.Invoice.Total.Should().Be(1284.00m, "1,020.00 net + 50.00 shipping + 214.00 VAT");
        order.Invoice.Number.Should().Be("INV-" + order.Number[3..]);
        order.Invoice.IssuedAtUtc.Should().Be(T0);
    }

    [Fact]
    public async Task Paying_a_later_order_with_the_code_issues_an_invoice_with_the_band_discount_only()
    {
        var (sut, _, _, clock) = Service();
        var earlier = await sut.CreateAsync(2, null, [(8, 1)], validateQuantity: true);
        await sut.PlaceAsync(earlier.Id);
        clock.UtcNow = T0.AddHours(1);
        var order = await sut.CreateAsync(2, "WELCOME", [(12, 2), (10, 1), (6, 1), (1, 1)], validateQuantity: true);
        await sut.PlaceAsync(order.Id);

        await sut.PayAsync(order.Id);

        order.Invoice!.Discount.Should().Be(120.00m, "not bob's first order: 10 % for the band; the code does not count");
        order.Invoice.Total.Should().Be(1356.00m, "1,080.00 net + 50.00 shipping + 226.00 VAT");
    }

    [Fact]
    public async Task Shipping_a_paid_order_stamps_the_time_from_the_clock()
    {
        var (sut, _, _, _) = Service();
        var order = await sut.CreateAsync(2, null, [(6, 1)], validateQuantity: true);
        await sut.PlaceAsync(order.Id);
        await sut.PayAsync(order.Id);

        await sut.ShipAsync(order.Id);

        order.Status.Should().Be(OrderStatus.Shipped);
        order.ShippedAtUtc.Should().Be(Now);
    }

    [Fact]
    public async Task Cancelling_a_placed_order_gives_the_stock_back()
    {
        var (sut, store, _, _) = Service();
        var order = await sut.CreateAsync(2, null, [(6, 2)], validateQuantity: true);
        await sut.PlaceAsync(order.Id);

        await sut.CancelAsync(order.Id);

        order.Status.Should().Be(OrderStatus.Cancelled);
        store.Product(6).Stock.Should().Be(40, "the 2 staplers taken at placing come back");
    }

    [Fact]
    public async Task A_shipped_order_cannot_be_cancelled()
    {
        var (sut, store, _, _) = Service();
        var order = await sut.CreateAsync(2, null, [(6, 2)], validateQuantity: true);
        await sut.PlaceAsync(order.Id);
        await sut.PayAsync(order.Id);
        await sut.ShipAsync(order.Id);

        Func<Task> act = () => sut.CancelAsync(order.Id);

        await act.Should().ThrowAsync<DomainException>().WithMessage("A shipped order cannot be cancelled.");
        order.Status.Should().Be(OrderStatus.Shipped);
        store.Product(6).Stock.Should().Be(38);
    }

    // ---- totals and the promo code -----------------------------------------------------------------------------------

    [Fact]
    public async Task Totals_take_the_tier_from_the_store_when_the_order_carries_no_customer()
    {
        var (sut, _, _, _) = Service();
        var order = new Order { Id = 11, CustomerId = 1, Status = OrderStatus.Draft,
            Lines = { new OrderLine { ProductId = 12, ProductName = "Standing desk", UnitPrice = 499.00m, Quantity = 2 },
                      new OrderLine { ProductId = 10, ProductName = "Office chair", UnitPrice = 189.00m, Quantity = 1 },
                      new OrderLine { ProductId = 6, ProductName = "Stapler", UnitPrice = 12.90m, Quantity = 1 },
                      new OrderLine { ProductId = 1, ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = 1 } } };

        var totals = await sut.TotalsAsync(order);

        totals.Discount.Should().Be(180.00m, "alice is a VIP: 15 % of 1,200.00 over the threshold");
    }

    [Fact]
    public async Task The_code_counts_on_a_customers_first_order()
    {
        var (sut, _, _, _) = Service();
        var order = await sut.CreateAsync(2, "WELCOME", [(6, 1)], validateQuantity: true);
        await sut.PlaceAsync(order.Id);

        bool applies = await sut.PromoAppliesAsync(order);

        applies.Should().BeTrue();
    }

    [Fact]
    public async Task The_code_does_not_count_when_an_earlier_order_was_placed()
    {
        var (sut, _, _, clock) = Service();
        var first = await sut.CreateAsync(2, null, [(8, 1)], validateQuantity: true);
        await sut.PlaceAsync(first.Id);
        clock.UtcNow = Now.AddMinutes(5);          // the second order comes later
        var second = await sut.CreateAsync(2, "WELCOME", [(6, 1)], validateQuantity: true);
        await sut.PlaceAsync(second.Id);

        bool applies = await sut.PromoAppliesAsync(second);

        applies.Should().BeFalse();
    }
}
