using System.Diagnostics;

namespace OrderFlow.Domain;

/// <summary>
/// The lines of an intended order, as the quote operation collects them before the quote is computed (release 1.4).
/// A product appears on one line; adding it again adds to that line's quantity. The quote page follows in the next release.
/// </summary>
/// <remarks>
/// Invariants, true between any two calls:
/// (1) every product appears on at most one line;
/// (2) every line has a quantity of at least 1 and a unit price that is not negative;
/// (3) <see cref="ItemCount"/> is the sum of the quantities and <see cref="Subtotal"/> is not negative.
/// </remarks>
public sealed class Basket
{
    private readonly List<OrderLine> _lines = new();

    /// <summary>The lines, one per product, in the order the products were first added.</summary>
    public IReadOnlyList<OrderLine> Lines => _lines;

    /// <summary>The number of items over all lines.</summary>
    public int ItemCount => _lines.Sum(l => l.Quantity);

    /// <summary>The sum of unit price × quantity over the lines.</summary>
    public decimal Subtotal => _lines.Sum(l => l.UnitPrice * l.Quantity);

    /// <summary>Adds a quantity of a product. A product already in the basket gets the quantity added to its line.</summary>
    /// <param name="product">The catalogue product. Required; its price is not negative.</param>
    /// <param name="quantity">At least 1; together with the quantity already on the product's line, no more than <see cref="int.MaxValue"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="product"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The quantity is less than 1, would overflow the line, or the price is negative.</exception>
    /// <remarks>Post-condition: the product has exactly one line, whose quantity grew by <paramref name="quantity"/>.</remarks>
    public void Add(Product product, int quantity)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(product.Price, nameof(product));

        var line = _lines.FirstOrDefault(l => l.ProductId == product.Id);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quantity, int.MaxValue - (line?.Quantity ?? 0));
        int before = line?.Quantity ?? 0;
        if (line is null)
            _lines.Add(new OrderLine
            {
                ProductId = product.Id, Product = product, ProductName = product.Name, UnitPrice = product.Price, Quantity = quantity,
            });
        else
            line.Quantity += quantity;

        Debug.Assert(_lines.Single(l => l.ProductId == product.Id).Quantity == before + quantity, "the product's line grew by the quantity added");
        CheckInvariant();
    }

    /// <summary>Sets the quantity on a product's line.</summary>
    /// <param name="productId">A product that is in the basket.</param>
    /// <param name="quantity">At least 1. To take a product out, use <see cref="Remove"/>.</param>
    /// <exception cref="ArgumentException">The product is not in the basket.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The quantity is less than 1.</exception>
    /// <remarks>Post-condition: the product's line has the given quantity; the other lines are unchanged.</remarks>
    public void ChangeQuantity(int productId, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        var line = _lines.FirstOrDefault(l => l.ProductId == productId)
                   ?? throw new ArgumentException($"Product {productId} is not in the basket.", nameof(productId));

        line.Quantity = quantity;

        Debug.Assert(line.Quantity == quantity, "the line has the new quantity");
        CheckInvariant();
    }

    /// <summary>Takes a product's line out of the basket.</summary>
    /// <param name="productId">Any product id; one that is not in the basket leaves it unchanged.</param>
    /// <returns>True if a line was taken out, false if the product was not in the basket.</returns>
    /// <remarks>Post-condition: no line for the product is left.</remarks>
    public bool Remove(int productId)
    {
        int removed = _lines.RemoveAll(l => l.ProductId == productId);

        Debug.Assert(_lines.All(l => l.ProductId != productId), "no line for the product is left");
        CheckInvariant();
        return removed > 0;
    }

    /// <summary>The quote of the basket under the given policy, for a customer of the given tier.</summary>
    public Quote QuoteFor(CustomerTier tier, string? promoCode, bool isFirstOrder, QuoteRules rules) =>
        Quoting.Calculate(_lines, tier, promoCode, isFirstOrder, rules);

    [Conditional("DEBUG")]
    private void CheckInvariant()
    {
        Debug.Assert(_lines.Select(l => l.ProductId).Distinct().Count() == _lines.Count, "a product appears on at most one line");
        Debug.Assert(_lines.All(l => l.Quantity >= 1 && l.UnitPrice >= 0m), "every line has a quantity of at least 1 and a price not below 0");
        Debug.Assert(Subtotal >= 0m, "the subtotal is not negative");
    }
}
