using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Application;
using OrderFlow.Domain;

namespace OrderFlow.Infrastructure;

/// <summary>
/// Release 1.6: hands a paid order to the carrier, records the consignment, marks the order shipped and tells the customer.
/// The rules are in kit/DISPATCH_POLICY.md.
/// </summary>
public sealed class DispatchService(OrderFlowDbContext db, HttpClient carrier, IEmailSender email, DispatchRules rules)
{
    private sealed record CarrierBooking(string TrackingNumber, string Reference);

    public async Task<Shipment> DispatchAsync(int orderId, CancellationToken ct = default)
    {
        var order = await db.Orders.Include(o => o.Customer).Include(o => o.Lines).Include(o => o.Invoice).Include(o => o.Shipment)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct) ?? throw new NotFoundException("Order not found.");
        if (order.Status != OrderStatus.Paid)
            throw new DomainException("Only a paid order can be dispatched.");
        if (order.Shipment is not null)
            throw new DomainException("The order has already been dispatched.");

        var now = DateTime.UtcNow;
        int items = order.Lines.Sum(l => l.Quantity);
        int parcels = (items + rules.ParcelSize - 1) / rules.ParcelSize;
        var customer = order.Customer!;
        bool international = !string.Equals(customer.Country, rules.HomeCountry, StringComparison.OrdinalIgnoreCase);
        bool express = customer.Tier == CustomerTier.VIP || (order.Invoice?.Total ?? 0m) > rules.ExpressThreshold;
        string service = express ? "express" : "standard";

        var collected = DateOnly.FromDateTime(now);
        if (now.Hour >= rules.CutOffHour || collected.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            collected = NextBusinessDay(collected);
        int transit = (express ? rules.ExpressTransitDays : rules.StandardTransitDays) + (international ? rules.InternationalExtraDays : 0);
        var promised = collected;
        for (int i = 0; i < transit; i++)
            promised = NextBusinessDay(promised);

        var response = await carrier.PostAsJsonAsync("consignments",
            new { reference = order.Number, parcels, service, name = customer.Name, address = customer.FullAddress }, ct);
        response.EnsureSuccessStatusCode();
        var booking = await response.Content.ReadFromJsonAsync<CarrierBooking>(ct)
                      ?? throw new InvalidOperationException("The carrier returned no booking.");

        var shipment = new Shipment
        {
            OrderId = order.Id,
            TrackingNumber = booking.TrackingNumber,
            Parcels = parcels,
            ServiceLevel = service,
            DispatchedAtUtc = now,
            PromisedDeliveryDate = promised,
        };
        db.Shipments.Add(shipment);
        order.Status = OrderStatus.Shipped;
        order.ShippedAtUtc = now;
        await db.SaveChangesAsync(ct);

        await email.SendAsync(customer.Email, $"Order {order.Number} shipped",
            $"Dear {customer.Name}, your order {order.Number} was handed to the carrier in {parcels} parcel(s) ({service}). " +
            $"Tracking number {booking.TrackingNumber}. Expected delivery by {promised:yyyy-MM-dd}.", ct);
        return shipment;
    }

    /// <summary>The paid orders waiting for dispatch, oldest payment first.</summary>
    public Task<List<Order>> QueueAsync(CancellationToken ct = default) =>
        db.Orders.Include(o => o.Customer).Include(o => o.Lines).Include(o => o.Invoice)
            .Where(o => o.Status == OrderStatus.Paid)
            .OrderBy(o => o.PaidAtUtc).ThenBy(o => o.Id)
            .ToListAsync(ct);

    private static DateOnly NextBusinessDay(DateOnly day)
    {
        do day = day.AddDays(1);
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        return day;
    }
}
