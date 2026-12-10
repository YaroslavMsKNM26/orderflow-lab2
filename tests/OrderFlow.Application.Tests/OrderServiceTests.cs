using System.Reflection;
using Moq;
using OrderFlow.Domain;

namespace OrderFlow.Application.Tests;

// The unit tests of OrderService, release 1.5. Written by a colleague with Moq: every collaborator is a mock, so the
// tests run with no database, no mail gateway and no clock, and every step the service takes is checked.
// Every test is green on release 1.5 as shipped.

public class OrderServiceTests
{
    private static readonly PricingRules Rules = new();
    private static readonly VariantOptions Variant = new();
    private static readonly DateTime T0 = new(2026, 3, 10, 9, 30, 0, DateTimeKind.Utc);

    private readonly Mock<IOrderFlowStore> _store = new();
    private readonly Mock<IEmailSender> _email = new();
    private readonly Mock<IClock> _clock = new();

    public OrderServiceTests()
    {
        _clock.Setup(c => c.UtcNow).Returns(T0);
        _store.Setup(s => s.GetCustomerAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(Bob());
        _store.Setup(s => s.GetProductAsync(6, It.IsAny<CancellationToken>())).ReturnsAsync(Stapler());
        _store.Setup(s => s.GetProductAsync(8, It.IsAny<CancellationToken>())).ReturnsAsync(Lamp());
    }

    // TEMPORARY (tasks 2–3): the service compares the draft's age with the wall clock, so the fake clock must stand near
    // the real time for a draft created through the service to be placeable. Task 4 removes this.
    private static readonly DateTime Now = DateTime.UtcNow;

    private static (OrderService Sut, InMemoryStore Store, SpyEmailSender Mail) Service()
    {
        var store = InMemoryStore.WithDemoData();
        var mail = new SpyEmailSender();
        return (new OrderService(store, mail, new FixedClock(Now), Variant, Rules, new StockGate()), store, mail);
    }

    private OrderService Sut() => new(_store.Object, _email.Object, _clock.Object, Variant, Rules, new StockGate());

    // Demo data as the store would return it.
    private static Customer Alice() => new() { Id = 1, Name = "Alice Koval", Email = "alice@example.com", Address = "Khreshchatyk St 22, apt 5", City = "Kyiv", Country = "Ukraine", Tier = CustomerTier.VIP };
    private static Customer Bob() => new() { Id = 2, Name = "Bob Melnyk", Email = "bob@example.com", Address = "Svobody Ave 10", City = "Lviv", Country = "Ukraine", Tier = CustomerTier.Regular };
    private static Product Stapler() => new() { Id = 6, Sku = "OFF-101", Name = "Stapler", Price = 12.90m, Stock = 40 };
    private static Product LaptopStand() => new() { Id = 7, Sku = "OFF-102", Name = "Laptop stand", Price = 39.90m, Stock = 2 };
    private static Product Lamp() => new() { Id = 8, Sku = "OFF-103", Name = "Desk lamp", Price = 45.00m, Stock = 25 };
    private static Product Chair() => new() { Id = 10, Sku = "FUR-202", Name = "Office chair", Price = 189.00m, Stock = 15 };
    private static Product Desk() => new() { Id = 12, Sku = "FUR-204", Name = "Standing desk", Price = 499.00m, Stock = 10 };

    /// <summary>An order as the store would return it: id 10, bob's, created yesterday (so that the draft has not expired), with the given lines.</summary>
    private static Order StoredOrder(OrderStatus status, string? promoCode, params (Product Product, int Quantity)[] lines)
    {
        var order = new Order
        {
            Id = 10, Number = "OF-20260310-09300042", CustomerId = 2, Customer = Bob(), Status = status, PromoCode = promoCode,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-1), PlacedAtUtc = status >= OrderStatus.Placed ? T0.AddMinutes(3) : null,
            PaidAtUtc = status >= OrderStatus.Paid ? T0.AddHours(2) : null,
        };
        foreach (var (p, q) in lines)
            order.Lines.Add(new OrderLine { ProductId = p.Id, Product = p, ProductName = p.Name, UnitPrice = p.Price, Quantity = q });
        return order;
    }

    private void StoreReturns(Order order) =>
        _store.Setup(s => s.GetOrderAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);

    // ---- creating ----------------------------------------------------------------------------------------------------

    [Fact] // NO ASSERTIONS LEFT after removing the Verify against a stub: candidate for deletion or a state assertion (task 3)
    public async Task Creating_an_order_asks_the_store_for_the_customer_exactly_once()
    {
        await Sut().CreateAsync(2, null, [(6, 1)], validateQuantity: true);

    }

    [Fact]
    public async Task Creating_an_order_adds_it_to_the_store_and_saves_once()
    {
        var order = await Sut().CreateAsync(2, null, [(6, 1), (8, 2)], validateQuantity: true);

        _store.Verify(s => s.Add(order), Times.Once);
        _store.Verify(s => s.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task The_same_product_twice_is_looked_up_twice_and_merged_into_one_line()
    {
        var order = await Sut().CreateAsync(2, null, [(6, 2), (6, 3)], validateQuantity: true);

        order.Lines.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public async Task The_core_method_merges_a_repeated_product_into_the_existing_line()
    {
        var sut = Sut();
        var order = new Order { CustomerId = 2, Customer = Bob() };
        var core = typeof(OrderService).GetMethod("AddLineCoreAsync", BindingFlags.NonPublic | BindingFlags.Instance);

        await (Task)core!.Invoke(sut, [order, 6, 2, true, CancellationToken.None])!;
        await (Task)core!.Invoke(sut, [order, 6, 3, true, CancellationToken.None])!;

        order.Lines.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public async Task A_new_order_gets_its_number_from_the_date_the_time_and_the_suffix()
    {
        OrderService.SuffixSource = () => 42;

        var order = await Sut().CreateAsync(2, null, [(6, 1)], validateQuantity: true);

        order.Number.Should().Be("OF-20260310-09300042");
        order.CreatedAtUtc.Should().Be(T0);
    }

    [Fact]
    public async Task Adding_a_line_to_a_placed_order_is_refused_and_nothing_is_saved()
    {
        StoreReturns(StoredOrder(OrderStatus.Placed, null, (Stapler(), 1)));

        Func<Task> act = () => Sut().AddLineAsync(10, 8, 1, validateQuantity: true);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Lines can only be added to a draft order.");
        _store.Verify(s => s.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---- placing -----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Placing_talks_to_the_store_the_gateway_and_the_store_again_in_that_order()
    {
        var order = new Order
        {
            Id = 10, Number = "OF-20260310-09300042", CustomerId = 2, Status = OrderStatus.Draft, CreatedAtUtc = DateTime.UtcNow.AddDays(-1),
            Lines = { new OrderLine { ProductId = 6, ProductName = "Stapler", UnitPrice = 12.90m, Quantity = 2 } },
        };
        var store = new Mock<IOrderFlowStore>();          // fresh mocks: the sequence below is their only set-up
        var email = new Mock<IEmailSender>();
        var sequence = new MockSequence();
        store.InSequence(sequence).Setup(s => s.GetOrderAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        store.InSequence(sequence).Setup(s => s.GetProductAsync(6, It.IsAny<CancellationToken>())).ReturnsAsync(Stapler());
        store.InSequence(sequence).Setup(s => s.GetCustomerAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(Bob());
        email.InSequence(sequence).Setup(e => e.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        store.InSequence(sequence).Setup(s => s.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var sut = new OrderService(store.Object, email.Object, _clock.Object, Variant, Rules, new StockGate());

        await sut.PlaceAsync(10);

        order.Status.Should().Be(OrderStatus.Placed);
        email.Verify(e => e.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        store.Verify(s => s.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact] // task 2: over the fake store, the spy and the clock
    public async Task Placing_an_order_reduces_the_stock_and_confirms_it_to_the_customer()
    {
        var (sut, store, mail) = Service();
        var order = await sut.CreateAsync(2, null, [(6, 2)], validateQuantity: true);

        await sut.PlaceAsync(order.Id);

        store.Product(6).Stock.Should().Be(38, "40 staplers less the 2 ordered");
        mail.ShouldHaveSentOneMessageTo("bob@example.com").AboutOrder(order.Number);
    }

    [Fact]
    public async Task Placing_an_order_for_more_than_the_stock_is_refused_and_nothing_is_sent_or_saved()
    {
        StoreReturns(StoredOrder(OrderStatus.Draft, null, (LaptopStand(), 3)));

        Func<Task> act = () => Sut().PlaceAsync(10);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Not enough stock for Laptop stand: 2 available.");
        _email.Verify(e => e.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _store.Verify(s => s.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task A_draft_older_than_thirty_days_cannot_be_placed()
    {
        var order = StoredOrder(OrderStatus.Draft, null, (Stapler(), 1));
        order.CreatedAtUtc = DateTime.UtcNow.AddDays(-31);
        StoreReturns(order);

        Func<Task> act = () => Sut().PlaceAsync(10);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*expired*");
    }

    [Fact]
    public async Task A_draft_created_yesterday_can_be_placed()
    {
        var order = StoredOrder(OrderStatus.Draft, null, (Stapler(), 1));
        order.CreatedAtUtc = DateTime.UtcNow.AddDays(-1);
        StoreReturns(order);

        await Sut().PlaceAsync(10);

        order.Status.Should().Be(OrderStatus.Placed);
    }

    // ---- paying, shipping, cancelling -------------------------------------------------------------------------------

    [Fact]
    public async Task Paying_issues_the_invoice_with_the_discount_the_service_says_applies()
    {
        var order = StoredOrder(OrderStatus.Placed, "WELCOME", (Desk(), 2), (Chair(), 1), (Stapler(), 1), (Lamp(), 0));
        order.Lines[3].Quantity = 1; order.Lines[3].UnitPrice = 0.10m; order.Lines[3].ProductName = "Paper clip";   // subtotal 1,200.00
        StoreReturns(order);
        var service = new Mock<OrderService>(_store.Object, _email.Object, _clock.Object, Variant, Rules, new StockGate()) { CallBase = true };
        service.Setup(s => s.PromoAppliesAsync(It.IsAny<Order>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);   // bob is not on his first order

        await service.Object.PayAsync(10);

        order.Status.Should().Be(OrderStatus.Paid);
        order.Invoice.Should().NotBeNull();
        order.Invoice!.Number.Should().Be("INV-20260310-09300042");
        order.Invoice.Discount.Should().Be(120.00m, "10 % for the band; the code does not count");
        order.Invoice.Total.Should().Be(1356.00m);
        order.Invoice.IssuedAtUtc.Should().Be(T0);
    }

    [Fact]
    public async Task Shipping_a_paid_order_stamps_the_time_from_the_clock()
    {
        var order = StoredOrder(OrderStatus.Paid, null, (Stapler(), 1));
        StoreReturns(order);

        await Sut().ShipAsync(10);

        order.Status.Should().Be(OrderStatus.Shipped);
        order.ShippedAtUtc.Should().Be(T0);
    }

    [Fact] // task 2: over the fake store, the spy and the clock
    public async Task Cancelling_a_placed_order_gives_the_stock_back()
    {
        var (sut, store, _) = Service();
        var order = await sut.CreateAsync(2, null, [(6, 2)], validateQuantity: true);
        await sut.PlaceAsync(order.Id);

        await sut.CancelAsync(order.Id);

        store.Orders.Single().Status.Should().Be(OrderStatus.Cancelled);
        store.Product(6).Stock.Should().Be(40, "the 2 staplers taken at placing come back");
    }

    // ---- totals and the promo code -----------------------------------------------------------------------------------

    [Fact]
    public async Task Totals_take_the_tier_from_the_store_when_the_order_carries_no_customer()
    {
        _store.Setup(s => s.GetCustomerAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Alice());
        var order = new Order { Id = 11, CustomerId = 1, Status = OrderStatus.Draft,
            Lines = { new OrderLine { ProductId = 12, ProductName = "Standing desk", UnitPrice = 499.00m, Quantity = 2 },
                      new OrderLine { ProductId = 10, ProductName = "Office chair", UnitPrice = 189.00m, Quantity = 1 },
                      new OrderLine { ProductId = 6, ProductName = "Stapler", UnitPrice = 12.90m, Quantity = 1 },
                      new OrderLine { ProductId = 1, ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = 1 } } };

        var totals = await Sut().TotalsAsync(order);

        totals.Discount.Should().Be(180.00m, "alice is a VIP: 15 % over the threshold");
    }

    [Fact]
    public async Task The_code_counts_on_a_customers_first_order()
    {
        var order = StoredOrder(OrderStatus.Placed, "WELCOME", (Stapler(), 1));
        _store.Setup(s => s.CountPlacedOrdersAsync(2, 10, It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(0);

        bool applies = await Sut().PromoAppliesAsync(order);

        applies.Should().BeTrue();
    }

    [Fact]
    public async Task The_code_does_not_count_when_an_earlier_order_was_placed()
    {
        var order = StoredOrder(OrderStatus.Placed, "WELCOME", (Stapler(), 1));
        _store.Setup(s => s.CountPlacedOrdersAsync(2, 10, It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);

        bool applies = await Sut().PromoAppliesAsync(order);

        applies.Should().BeFalse();
    }
}
