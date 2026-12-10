using Microsoft.EntityFrameworkCore;
using OrderFlow.Application;
using OrderFlow.Application.Tests;
using OrderFlow.Domain;
using OrderFlow.Infrastructure;

namespace OrderFlow.Integration.Tests;

[CollectionDefinition("Database", DisableParallelization = true)]
public sealed class DatabaseCollection;

/// <summary>A carrier spy whose bookings can be held, so that two dispatches can be made to overlap.</summary>
public sealed class CarrierSpy : ICarrierGateway
{
    private readonly object _lock = new();
    private TaskCompletionSource? _gate;
    private readonly TaskCompletionSource _twoHeld = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public List<CarrierConsignment> Booked { get; } = new();
    public int Holding { get; private set; }

    /// <summary>Completes when two bookings are being held: no polling, no wall clock in the test.</summary>
    public Task TwoBookingsHeld => _twoHeld.Task;

    public void HoldBookings() => _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    public void ReleaseBookings() => _gate?.TrySetResult();

    public async Task<CarrierBooking> BookAsync(CarrierConsignment consignment, CancellationToken ct = default)
    {
        int n;
        lock (_lock) { Booked.Add(consignment); n = Booked.Count; }
        if (_gate is { } gate)
        {
            lock (_lock) { Holding++; if (Holding == 2) _twoHeld.TrySetResult(); }
            await gate.Task;
        }
        return new CarrierBooking($"NP-SPY-{n:D4}", consignment.Reference);
    }
}

/// <summary>
/// Base of the integration tests: a real SQLite file (the database OrderFlow ships with), the schema created once per
/// process, reference data seeded when the catalogue is empty, ordinary data deleted at the start of every test.
/// </summary>
public abstract class IntegrationTests
{
    protected static readonly string DbPath = Path.Combine(Path.GetTempPath(), "orderflow-integration-variant11.db");
    private static readonly Lazy<bool> Schema = new(() =>
    {
        using var db = NewContext();
        db.Database.EnsureCreated();
        SeedData.EnsureSeeded(db, new PricingRules());
        return true;
    });

    protected static readonly DateTime Monday10 = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
    protected readonly CarrierSpy Carrier = new();
    protected readonly SpyEmailSender Mail = new();
    protected readonly FixedClock Clock = new(Monday10);
    protected static readonly DispatchRules Rules = VariantOptions.DispatchRulesFor(11);

    protected IntegrationTests()
    {
        _ = Schema.Value;
        using var db = NewContext();
        db.Database.ExecuteSqlRaw("DELETE FROM Shipments; DELETE FROM OrderLines; DELETE FROM Invoices; DELETE FROM Orders;");
    }

    private static OrderFlowDbContext NewContext() =>
        new(new DbContextOptionsBuilder<OrderFlowDbContext>().UseSqlite($"Data Source={DbPath}").Options);

    protected static OrderFlowDbContext Context() => NewContext();

    private static int _sequence;

    /// <summary>Object Mother: writes an order in its own context and returns its id.</summary>
    protected static async Task<int> CreateOrder(OrderStatus status = OrderStatus.Paid, int customerId = 2, DateTime? paidAtUtc = null,
        DateTime? createdAtUtc = null, params (int ProductId, int Quantity)[] lines)
    {
        await using var db = Context();
        var created = createdAtUtc ?? Monday10.AddDays(-2);
        var order = new Order
        {
            Number = $"OF-{created:yyyyMMdd}-{created:HHmmss}{Interlocked.Increment(ref _sequence) % 90 + 10}",
            CustomerId = customerId, Status = status, CreatedAtUtc = created,
            PlacedAtUtc = status >= OrderStatus.Placed ? created.AddMinutes(3) : null,
            PaidAtUtc = status >= OrderStatus.Paid ? paidAtUtc ?? created.AddHours(1) : null,
        };
        foreach (var (productId, quantity) in lines.Length == 0 ? [(6, 1)] : lines)
        {
            var product = await db.Products.SingleAsync(p => p.Id == productId);
            order.Lines.Add(new OrderLine { ProductId = productId, ProductName = product.Name, UnitPrice = product.Price, Quantity = quantity });
        }
        if (status >= OrderStatus.Paid)
            order.Invoice = new Invoice { Number = "INV-" + order.Number[3..], IssuedAtUtc = order.PaidAtUtc!.Value, BillToName = "Bob Melnyk", Total = 400.00m };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order.Id;
    }

    /// <summary>The act decorator: the controller over a fresh context and the real store.</summary>
    protected async Task Execute(Func<DispatchService, Task> action)
    {
        await using var db = Context();
        var store = new EfStore(db, new PricingRules(), new VariantOptions());
        await action(new DispatchService(store, Carrier, Mail, Clock, Rules));
    }

    protected async Task<T> Execute<T>(Func<DispatchService, Task<T>> action)
    {
        await using var db = Context();
        var store = new EfStore(db, new PricingRules(), new VariantOptions());
        return await action(new DispatchService(store, Carrier, Mail, Clock, Rules));
    }

    /// <summary>Reads the order back through the store code the controller uses, in a fresh context.</summary>
    protected static async Task<Order> QueryOrder(int id)
    {
        await using var db = Context();
        return (await new EfStore(db, new PricingRules(), new VariantOptions()).GetOrderAsync(id))!;
    }

    protected static async Task<int> CountShipments(int orderId)
    {
        await using var db = Context();
        return await db.Shipments.CountAsync(s => s.OrderId == orderId);
    }
}

public static class OrderAssertions
{
    public static Order ShouldBeShipped(this Order order, DateTime at)
    {
        order.Status.Should().Be(OrderStatus.Shipped);
        order.ShippedAtUtc.Should().Be(at);
        return order;
    }

    public static Order WithConsignment(this Order order, string tracking, int parcels, string service, DateOnly promised)
    {
        order.Shipment.Should().NotBeNull("a dispatched order carries its consignment");
        order.Shipment!.Should().BeEquivalentTo(new { TrackingNumber = tracking, Parcels = parcels, ServiceLevel = service, PromisedDeliveryDate = promised });
        return order;
    }
}
