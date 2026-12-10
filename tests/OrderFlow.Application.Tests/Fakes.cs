using OrderFlow.Domain;

namespace OrderFlow.Application.Tests;

/// <summary>
/// A working in-memory implementation of the store. The real store is a managed dependency (a SQLite file only this
/// application reads), so the unit tests replace it with a fake and assert on the state it holds afterwards.
/// </summary>
public sealed class InMemoryStore : IOrderFlowStore
{
    public List<Product> Products { get; } = new();
    public List<Customer> Customers { get; } = new();
    public List<Order> Orders { get; } = new();
    public int Saves { get; private set; }
    private int _nextOrderId = 1;

    /// <summary>Two customers and six products with the ids, prices and stock of the demo catalogue.</summary>
    public static InMemoryStore WithDemoData()
    {
        var store = new InMemoryStore();
        store.Customers.Add(new Customer { Id = 1, Name = "Alice Koval", Email = "alice@example.com", Address = "Khreshchatyk St 22, apt 5", City = "Kyiv", Country = "Ukraine", Tier = CustomerTier.VIP });
        store.Customers.Add(new Customer { Id = 2, Name = "Bob Melnyk", Email = "bob@example.com", Address = "Svobody Ave 10", City = "Lviv", Country = "Ukraine", Tier = CustomerTier.Regular });
        store.Products.Add(new Product { Id = 1, Sku = "STA-001", Name = "Paper clip", Price = 0.10m, Stock = 500 });
        store.Products.Add(new Product { Id = 6, Sku = "OFF-101", Name = "Stapler", Price = 12.90m, Stock = 40 });
        store.Products.Add(new Product { Id = 7, Sku = "OFF-102", Name = "Laptop stand", Price = 39.90m, Stock = 2 });
        store.Products.Add(new Product { Id = 8, Sku = "OFF-103", Name = "Desk lamp", Price = 45.00m, Stock = 25 });
        store.Products.Add(new Product { Id = 10, Sku = "FUR-202", Name = "Office chair", Price = 189.00m, Stock = 15 });
        store.Products.Add(new Product { Id = 12, Sku = "FUR-204", Name = "Standing desk", Price = 499.00m, Stock = 10 });
        return store;
    }

    public Product Product(int id) => Products.Single(p => p.Id == id);

    public Task<List<Product>> SearchProductsAsync(string? q, CancellationToken ct = default) =>
        Task.FromResult(Products.Where(p => string.IsNullOrWhiteSpace(q)
            || p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || p.Sku.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList());

    public Task<Product?> GetProductAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Products.FirstOrDefault(p => p.Id == id));

    public Task<List<Customer>> GetCustomersAsync(CancellationToken ct = default) => Task.FromResult(Customers.ToList());

    public Task<Customer?> GetCustomerAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Customers.FirstOrDefault(c => c.Id == id));

    public Task<Order?> GetOrderAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Orders.FirstOrDefault(o => o.Id == id));

    public Task<(List<Order> Items, int Total)> SearchOrdersAsync(int? customerId, string? q, bool caseSensitive, int page, int pageSize,
        CancellationToken ct = default)
    {
        var cmp = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var all = Orders.Where(o => customerId is null || o.CustomerId == customerId)
            .Where(o => string.IsNullOrWhiteSpace(q) || o.Number.Contains(q, cmp) || (o.Customer?.Name ?? "").Contains(q, cmp))
            .OrderByDescending(o => o.CreatedAtUtc).ToList();
        return Task.FromResult((all.Skip((page - 1) * pageSize).Take(pageSize).ToList(), all.Count));
    }

    /// <summary>The same four conditions as EfStore: same customer, another order, placed before the moment, not cancelled.</summary>
    public Task<int> CountPlacedOrdersAsync(int customerId, int excludingOrderId, DateTime placedBeforeUtc, CancellationToken ct = default) =>
        Task.FromResult(Orders.Count(o => o.CustomerId == customerId && o.Id != excludingOrderId
                                          && o.PlacedAtUtc != null && o.PlacedAtUtc < placedBeforeUtc
                                          && o.Status != OrderStatus.Cancelled));

    /// <summary>The same reading as EfStore: paid, no consignment yet, oldest payment first, then by id.</summary>
    public Task<List<Order>> OrdersAwaitingDispatchAsync(CancellationToken ct = default) =>
        Task.FromResult(Orders.Where(o => o.Status == OrderStatus.Paid && o.Shipment is null)
            .OrderBy(o => o.PaidAtUtc).ThenBy(o => o.Id).ToList());

    /// <summary>Gives the order an id, as the database does when the order is saved.</summary>
    public void Add(Order order)
    {
        if (order.Id == 0) order.Id = _nextOrderId++;
        Orders.Add(order);
    }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        Saves++;
        return Task.CompletedTask;
    }

    public Task ResetAsync(CancellationToken ct = default)
    {
        Orders.Clear();
        return Task.CompletedTask;
    }
}

/// <summary>The mail gateway is an unmanaged dependency: its messages reach the customer. The spy records them.</summary>
public sealed class SpyEmailSender : IEmailSender
{
    public sealed record Message(string To, string Subject, string Body);
    public List<Message> Sent { get; } = new();

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        Sent.Add(new Message(to, subject, body));
        return Task.CompletedTask;
    }

    public SpyEmailSender ShouldHaveSentOneMessageTo(string address)
    {
        if (Sent.Count != 1)
            throw new Xunit.Sdk.XunitException($"Expected exactly one message, but {Sent.Count} were sent.");
        if (Sent[0].To != address)
            throw new Xunit.Sdk.XunitException($"Expected the message to go to {address}, but it went to {Sent[0].To}.");
        return this;
    }

    public SpyEmailSender AboutOrder(string number)
    {
        if (!Sent[^1].Subject.Contains(number) && !Sent[^1].Body.Contains(number))
            throw new Xunit.Sdk.XunitException($"Expected the message to name order {number}.");
        return this;
    }

    public void ShouldHaveSentNothing()
    {
        if (Sent.Count != 0)
            throw new Xunit.Sdk.XunitException($"Expected no message, but {Sent.Count} were sent, the first to {Sent[0].To}.");
    }
}

/// <summary>A clock the test sets.</summary>
public sealed class FixedClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
}
