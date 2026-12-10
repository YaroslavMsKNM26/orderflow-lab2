using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>Every VAT scheme honours the base contract: for any taxable amount that is not negative, the VAT is not negative and not more than the amount.</summary>
public class VatSchemeContractTests
{
    public static TheoryData<VatScheme, decimal> SchemesAndAmounts()
    {
        var data = new TheoryData<VatScheme, decimal>();
        VatScheme[] schemes = [new StandardVat(), new ReducedVat(), new ReverseChargeVat(), new ExportVat(), new AllowanceVat()];
        decimal[] amounts = [0m, 1_000m, 12_000m]; // zero, typical, large (over 10,000)
        foreach (var scheme in schemes)
            foreach (var amount in amounts)
                data.Add(scheme, amount);
        return data;
    }

    [Theory]
    [MemberData(nameof(SchemesAndAmounts))]
    public void A_scheme_charges_VAT_between_zero_and_the_taxable_amount(VatScheme scheme, decimal taxable)
    {
        var vat = scheme.VatFor(taxable);

        vat.Should().BeInRange(0m, taxable, "the base contract of VatScheme promises it for any taxable amount that is not negative");
    }
}
