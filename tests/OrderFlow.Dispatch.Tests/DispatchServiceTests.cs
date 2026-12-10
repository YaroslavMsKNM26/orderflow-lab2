using OrderFlow.Application;
using OrderFlow.Application.Tests;
using OrderFlow.Domain;

namespace OrderFlow.Dispatch.Tests;

/// <summary>Records every consignment and answers with a tracking number. The carrier is the unmanaged dependency.</summary>
public sealed class CarrierSpy : ICarrierGateway
{
    public List<CarrierConsignment> Booked { get; } = new();

    public Task<CarrierBooking> BookAsync(CarrierConsignment consignment, CancellationToken ct = default)
    {
        Booked.Add(consignment);
        return Task.FromResult(new CarrierBooking($"NP-SPY-{Booked.Count:D4}", consignment.Reference));
    }
}

/// <summary>The controller over the fake store, the carrier spy, the mail spy and a fixed clock.</summary>
public class DispatchServiceTests
{
    private static readonly DateTime Monday10 = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);

    private static (DispatchService Sut, InMemoryStore Store, CarrierSpy Carrier, SpyEmailSender Mail) Service()
    {
        var store = InMemoryStore.WithDemoData();
        var carrier = new CarrierSpy();
        var mail = new SpyEmailSender();
        return (new DispatchService(store, carrier, mail, new FixedClock(Monday10), Policy.Rules), store, carrier, mail);
    }

    private static Order AddOrder(InMemoryStore store, OrderStatus status, int quantity, DateTime? paidAt = null, int customerId = 2)
    {
        var customer = store.Customers.Single(c => c.Id == customerId);
        var order = new Order
        {
            Number = $"OF-20261207-1000{store.Orders.Count + 10}", CustomerId = customerId, Customer = customer, Status = status,
            PaidAtUtc = paidAt, Invoice = status >= OrderStatus.Paid ? new Invoice { Total = 400.00m } : null,
        };
        order.Lines.Add(new OrderLine { ProductId = 6, ProductName = "Stapler", UnitPrice = 12.90m, Quantity = quantity });
        store.Add(order);
        return order;
    }

    [Fact]
    public async Task A_paid_order_of_two_parcels_is_booked_with_the_carrier_recorded_and_the_customer_told()
    {
        var (sut, store, carrier, mail) = Service();
        var order = AddOrder(store, OrderStatus.Paid, 25, Monday10.AddDays(-1));

        await sut.DispatchAsync(order.Id);

        var stored = store.Orders.Single();
        stored.Status.Should().Be(OrderStatus.Shipped);
        stored.ShippedAtUtc.Should().Be(Monday10);
        stored.Shipment!.TrackingNumber.Should().Be("NP-SPY-0001");
        stored.Shipment.PromisedDeliveryDate.Should().Be(new DateOnly(2026, 12, 9), "collected Monday, two business days standard");
        carrier.Booked.Should().ContainSingle().Which.Should().Be(
            new CarrierConsignment(order.Number, 2, "standard", "Bob Melnyk", "Svobody Ave 10, Lviv, Ukraine"));
        mail.ShouldHaveSentOneMessageTo("bob@example.com").AboutOrder(order.Number);
        mail.Sent[0].Body.Should().Contain("NP-SPY-0001").And.Contain("2026-12-09");
    }

    [Fact]
    public async Task An_unknown_order_is_not_found()
    {
        var (sut, _, carrier, _) = Service();

        Func<Task> act = () => sut.DispatchAsync(99);

        await act.Should().ThrowAsync<NotFoundException>();
        carrier.Booked.Should().BeEmpty();
    }

    [Fact]
    public async Task A_placed_order_is_refused_before_the_carrier_is_asked()
    {
        var (sut, store, carrier, mail) = Service();
        var order = AddOrder(store, OrderStatus.Placed, 1);

        Func<Task> act = () => sut.DispatchAsync(order.Id);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Only a paid order can be dispatched.");
        carrier.Booked.Should().BeEmpty();
        mail.ShouldHaveSentNothing();
        order.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public async Task The_queue_is_the_paid_orders_without_a_consignment_oldest_payment_first()
    {
        var (sut, store, _, _) = Service();
        var later = AddOrder(store, OrderStatus.Paid, 1, Monday10.AddHours(-1));
        var earlier = AddOrder(store, OrderStatus.Paid, 1, Monday10.AddHours(-5));
        AddOrder(store, OrderStatus.Placed, 1);

        var queue = await sut.QueueAsync();

        queue.Select(o => o.Id).Should().Equal(earlier.Id, later.Id);
    }
}
