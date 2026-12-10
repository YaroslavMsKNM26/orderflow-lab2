namespace OrderFlow.Domain;

public enum CustomerTier { Regular = 0, VIP = 1 }

public enum OrderStatus { Draft = 0, Placed = 1, Paid = 2, Shipped = 3, Cancelled = 4 }

public class DomainException(string message) : Exception(message);

public class NotFoundException(string message) : Exception(message);

public class ForbiddenException(string message) : Exception(message);

public class Product
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
}

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public string Country { get; set; } = "";
    public CustomerTier Tier { get; set; }

    public string FullAddress => $"{Address}, {City}, {Country}";
}

public class OrderLine
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public string ProductName { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}

public class Order
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Draft;
    public string? PromoCode { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PlacedAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public DateTime? ShippedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public List<OrderLine> Lines { get; set; } = new();
    public Invoice? Invoice { get; set; }
    /// <summary>The carrier consignment of a dispatched order (release 1.6); null until the order is dispatched.</summary>
    public Shipment? Shipment { get; set; }

    /// <summary>D1: null when the order can be dispatched, otherwise the reason it cannot.</summary>
    public string? CanDispatch() => Status switch
    {
        OrderStatus.Paid when Shipment is not null => "The order has already been dispatched.",
        OrderStatus.Paid => null,
        OrderStatus.Shipped => "The order has already been shipped.",
        OrderStatus.Cancelled => "A cancelled order cannot be dispatched.",
        _ => "Only a paid order can be dispatched.",
    };

    /// <summary>
    /// D7, the order's part: records the consignment and marks the order shipped at <paramref name="nowUtc"/>.
    /// Pre-condition: <see cref="CanDispatch"/> returns null.
    /// </summary>
    public Shipment Dispatch(DispatchPlan plan, string trackingNumber, DateTime nowUtc)
    {
        if (CanDispatch() is { } reason)
            throw new InvalidOperationException(reason);
        ArgumentException.ThrowIfNullOrWhiteSpace(trackingNumber);

        Shipment = new Shipment
        {
            OrderId = Id,
            Order = this,
            TrackingNumber = trackingNumber,
            Parcels = plan.Parcels,
            ServiceLevel = plan.ServiceLevel,
            DispatchedAtUtc = nowUtc,
            PromisedDeliveryDate = plan.PromisedDelivery,
        };
        Status = OrderStatus.Shipped;
        ShippedAtUtc = nowUtc;
        return Shipment;
    }
}

public class Invoice
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public int OrderId { get; set; }
    public Order? Order { get; set; }
    public DateTime IssuedAtUtc { get; set; }
    public string BillToName { get; set; } = "";
    public string BillToAddress { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Shipping { get; set; }
    public decimal Net { get; set; }
    public decimal Vat { get; set; }
    public decimal Total { get; set; }
}

/// <summary>A consignment handed to the carrier (release 1.6). One per order.</summary>
public class Shipment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }
    public string TrackingNumber { get; set; } = "";
    public int Parcels { get; set; }
    public string ServiceLevel { get; set; } = "";
    public DateTime DispatchedAtUtc { get; set; }
    public DateOnly PromisedDeliveryDate { get; set; }
}
