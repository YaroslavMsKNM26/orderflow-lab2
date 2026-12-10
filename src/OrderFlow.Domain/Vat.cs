namespace OrderFlow.Domain;

/// <summary>
/// The VAT scheme of a market (release 1.4). The quote engine charges VAT on the net amount plus shipping through
/// the scheme of the market the quote is for, and knows nothing about the scheme beyond this class.
/// Contract of every scheme: the taxable amount handed in is never negative; the VAT handed back is never negative
/// and never more than the taxable amount.
/// </summary>
public abstract class VatScheme
{
    /// <summary>The name shown on the quote.</summary>
    public abstract string Name { get; }

    /// <summary>The VAT on a taxable amount, before rounding.</summary>
    /// <param name="taxable">The amount VAT is charged on. Never negative.</param>
    /// <returns>The VAT. Never negative, never more than <paramref name="taxable"/>.</returns>
    public abstract decimal VatFor(decimal taxable);
}

/// <summary>The standard rate of the home market.</summary>
public sealed class StandardVat(decimal rate = 0.20m) : VatScheme
{
    public decimal Rate => rate;
    public override string Name => $"Standard VAT {rate * 100:0} %";
    public override decimal VatFor(decimal taxable) => taxable * rate;
}

/// <summary>The reduced rate some markets apply to office supplies.</summary>
public sealed class ReducedVat(decimal rate = 0.07m) : VatScheme
{
    public decimal Rate => rate;
    public override string Name => $"Reduced VAT {rate * 100:0} %";
    public override decimal VatFor(decimal taxable) => taxable * rate;
}

/// <summary>Business customers in another member state account for the VAT themselves: the quote carries none.</summary>
public sealed class ReverseChargeVat : VatScheme
{
    public override string Name => "Reverse charge";
    public override decimal VatFor(decimal taxable) => 0m;
}

/// <summary>
/// Exports outside the VAT area: zero-rated. Consignments over the customs limit need a customs declaration,
/// which <see cref="NeedsCustomsDeclaration"/> reports.
/// </summary>
public sealed class ExportVat(decimal customsLimit = 10_000m) : VatScheme
{
    public decimal CustomsLimit => customsLimit;
    public override string Name => "Export";
    /// <summary>Zero-rated for any amount. Whether a consignment needs a customs declaration is a separate check
    /// (<see cref="NeedsCustomsDeclaration"/>), not a pre-condition of the VAT: the base contract accepts any amount.</summary>
    public override decimal VatFor(decimal taxable) => 0m;

    /// <summary>A consignment over the customs limit needs a customs declaration before it ships.</summary>
    public bool NeedsCustomsDeclaration(decimal taxable) => taxable > customsLimit;
}

/// <summary>A market with a tax-free allowance per order: VAT is charged on the part of the amount over the allowance.</summary>
public sealed class AllowanceVat(decimal rate = 0.20m, decimal allowance = 2_000m) : VatScheme
{
    public decimal Rate => rate;
    public decimal Allowance => allowance;
    public override string Name => $"VAT {rate * 100:0} % over an allowance of {allowance:0.00}";
    public override decimal VatFor(decimal taxable) => Math.Max(0m, taxable - allowance) * rate;
}
