using OrderFlow.Domain;

namespace OrderFlow.Application;

/// <summary>
/// Release 1.6, after the split: the controller of the dispatch step. It reads, asks the domain, acts on the verdict,
/// records and notifies; the rules are in <see cref="Dispatching"/> and <see cref="Order.CanDispatch"/>.
/// </summary>
public sealed class DispatchService(IOrderFlowStore store, ICarrierGateway carrier, IEmailSender email, IClock clock, DispatchRules rules)
{
    public async Task<Shipment> DispatchAsync(int orderId, CancellationToken ct = default)
    {
        var order = await store.GetOrderAsync(orderId, ct) ?? throw new NotFoundException("Order not found.");
        if (order.CanDispatch() is { } reason)
            throw new DomainException(reason);
        var now = clock.UtcNow;
        var plan = Dispatching.Plan(order, now, rules);
        var customer = order.Customer!;
        var booking = await carrier.BookAsync(
            new CarrierConsignment(order.Number, plan.Parcels, plan.ServiceLevel, customer.Name, customer.FullAddress), ct);
        var shipment = order.Dispatch(plan, booking.TrackingNumber, now);
        await store.SaveChangesAsync(ct);
        await email.SendAsync(customer.Email, $"Order {order.Number} shipped",
            $"Dear {customer.Name}, your order {order.Number} was handed to the carrier in {plan.Parcels} parcel(s) ({plan.ServiceLevel}). " +
            $"Tracking number {booking.TrackingNumber}. Expected delivery by {plan.PromisedDelivery:yyyy-MM-dd}.", ct);
        return shipment;
    }

    /// <summary>The paid orders waiting for dispatch, oldest payment first.</summary>
    public Task<List<Order>> QueueAsync(CancellationToken ct = default) => store.OrdersAwaitingDispatchAsync(ct);
}
