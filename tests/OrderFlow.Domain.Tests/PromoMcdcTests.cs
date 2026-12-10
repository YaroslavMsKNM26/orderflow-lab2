using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>
/// MC/DC for rule 4: the code earns its rate when A (the code matches) and B (subtotal ≥ PromoMinimum)
/// and (C (first order) or D (VIP)). Five rows of the truth table: 2, 3, 4, 6, 10.
/// </summary>
public class PromoMcdcTests
{
    public static TheoryData<string, decimal, bool, CustomerTier, bool> Rows()
    {
        var m = Policy.Rules.PromoMinimum;
        return new()
        {
            { "WELCOME", m, true, CustomerTier.Regular, true },         // row 2:  A B C ¬D → true
            { "WELCOME", m, false, CustomerTier.VIP, true },            // row 3:  A B ¬C D → true
            { "WELCOME", m, false, CustomerTier.Regular, false },       // row 4:  A B ¬C ¬D → false (pairs C: 2–4, D: 3–4)
            { "WELCOME", m - 0.01m, true, CustomerTier.Regular, false },// row 6:  A ¬B C ¬D → false (pair B: 2–6)
            { "GOODBYE", m, true, CustomerTier.Regular, false },        // row 10: ¬A B C ¬D → false (pair A: 2–10)
        };
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void The_promo_decision_follows_the_code_the_minimum_and_first_order_or_VIP(
        string code, decimal subtotal, bool isFirstOrder, CustomerTier tier, bool expected)
    {
        var applies = Quoting.PromoApplies(code, subtotal, isFirstOrder, tier, Policy.Rules);

        applies.Should().Be(expected);
    }
}
