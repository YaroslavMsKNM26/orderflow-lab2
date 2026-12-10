using Microsoft.EntityFrameworkCore;
using OrderFlow.Domain;

namespace OrderFlow.Integration.Tests;

[Collection("Database")]
public class DispatchIntegrationTests : IntegrationTests
{
    [Fact]
    public async Task A_paid_order_is_dispatched_recorded_and_read_back()
    {
        int id = await CreateOrder(OrderStatus.Paid, lines: [(6, 25)]);

        await Execute(x => x.DispatchAsync(id));

        var order = await QueryOrder(id);
        order.ShouldBeShipped(Monday10).WithConsignment("NP-SPY-0001", 2, "standard", new DateOnly(2026, 12, 9));
        Carrier.Booked.Should().ContainSingle();
        Mail.ShouldHaveSentOneMessageTo("bob@example.com").AboutOrder(order.Number);
    }

    [Fact]
    public async Task The_queue_holds_the_paid_orders_oldest_payment_first_not_oldest_creation()
    {
        await CreateOrder(OrderStatus.Draft);
        await CreateOrder(OrderStatus.Placed);
        int paidFirst = await CreateOrder(OrderStatus.Paid, createdAtUtc: Monday10.AddDays(-1), paidAtUtc: Monday10.AddHours(-20));
        int paidSecond = await CreateOrder(OrderStatus.Paid, createdAtUtc: Monday10.AddDays(-3), paidAtUtc: Monday10.AddHours(-2));
        await CreateOrder(OrderStatus.Shipped);

        var queue = await Execute(x => x.QueueAsync());

        queue.Select(o => o.Id).Should().Equal([paidFirst, paidSecond], "paid earlier comes first, although it was created later");
    }

    [Fact]
    public async Task The_database_refuses_a_second_consignment_for_the_same_order()
    {
        int id = await CreateOrder(OrderStatus.Paid);
        await Execute(x => x.DispatchAsync(id));
        await using var db = Context();
        db.Shipments.Add(new Shipment { OrderId = id, TrackingNumber = "NP-DUPLICATE", Parcels = 1, ServiceLevel = "standard" });

        var act = () => db.SaveChangesAsync();

        (await act.Should().ThrowAsync<DbUpdateException>()).WithInnerException<Exception>()
            .WithMessage("*UNIQUE constraint failed: Shipments.OrderId*");
    }

    [Fact]
    public async Task Two_dispatches_that_both_read_the_order_as_paid_end_in_one_consignment()
    {
        int id = await CreateOrder(OrderStatus.Paid);
        Carrier.HoldBookings();

        var first = Execute(x => x.DispatchAsync(id));
        var second = Execute(x => x.DispatchAsync(id));
        var waited = DateTime.UtcNow.AddSeconds(10);
        while (Carrier.Holding < 2 && DateTime.UtcNow < waited) await Task.Delay(10);
        Carrier.ReleaseBookings();
        var outcomes = await Task.WhenAll(Outcome(first), Outcome(second));

        outcomes.Count(e => e is null).Should().Be(1, "exactly one dispatch succeeds");
        outcomes.Single(e => e is not null).Should().BeOfType<DomainException>()
            .Which.Message.Should().Be("The order has already been dispatched.");
        (await CountShipments(id)).Should().Be(1);
        (await QueryOrder(id)).Status.Should().Be(OrderStatus.Shipped);
        Carrier.Booked.Should().HaveCount(2, "the carrier was asked twice before the database refused the second");
        Mail.Sent.Should().ContainSingle();
    }

    private static async Task<Exception?> Outcome(Task task)
    {
        try { await task; return null; }
        catch (Exception e) { return e; }
    }
}
