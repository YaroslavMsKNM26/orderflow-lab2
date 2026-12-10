using OrderFlow.Domain;

namespace OrderFlow.Dispatch.Tests;

/// <summary>Rule D1 on the order: CanDispatch / Dispatch.</summary>
public class OrderDispatchTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DispatchPlan Plan = new(2, "standard", new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 9));

    [Theory]
    [InlineData(OrderStatus.Draft, "Only a paid order can be dispatched.")]
    [InlineData(OrderStatus.Placed, "Only a paid order can be dispatched.")]
    [InlineData(OrderStatus.Shipped, "The order has already been shipped.")]
    [InlineData(OrderStatus.Cancelled, "A cancelled order cannot be dispatched.")]
    public void Only_a_paid_order_can_be_dispatched(OrderStatus status, string reason)
    {
        var order = new Order { Status = status };

        order.CanDispatch().Should().Be(reason);
    }

    [Fact]
    public void A_paid_order_without_a_consignment_can_be_dispatched()
    {
        new Order { Status = OrderStatus.Paid }.CanDispatch().Should().BeNull();
    }

    [Fact]
    public void A_paid_order_that_already_has_a_consignment_cannot_be_dispatched_again()
    {
        var order = new Order { Status = OrderStatus.Paid, Shipment = new Shipment { TrackingNumber = "NP1" } };

        order.CanDispatch().Should().Be("The order has already been dispatched.");
    }

    [Fact]
    public void Dispatching_a_paid_order_records_the_shipment_and_marks_the_order_shipped()
    {
        var order = new Order { Id = 7, Status = OrderStatus.Paid };

        var shipment = order.Dispatch(Plan, "NP261207000001", Now);

        order.Status.Should().Be(OrderStatus.Shipped);
        order.ShippedAtUtc.Should().Be(Now);
        order.Shipment.Should().BeSameAs(shipment);
        shipment.Should().BeEquivalentTo(new
        {
            OrderId = 7, TrackingNumber = "NP261207000001", Parcels = 2, ServiceLevel = "standard",
            DispatchedAtUtc = Now, PromisedDeliveryDate = new DateOnly(2026, 12, 9),
        });
    }

    [Fact]
    public void Dispatching_a_draft_is_refused_and_changes_nothing()
    {
        var order = new Order { Status = OrderStatus.Draft };

        var act = () => order.Dispatch(Plan, "NP261207000001", Now);

        act.Should().Throw<InvalidOperationException>().WithMessage("Only a paid order can be dispatched.");
        order.Status.Should().Be(OrderStatus.Draft);
        order.Shipment.Should().BeNull();
    }
}
