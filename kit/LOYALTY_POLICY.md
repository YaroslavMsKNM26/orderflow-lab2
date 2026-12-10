# OrderFlow — loyalty points on quotes (release 1.4, approved; not yet implemented)

From release 1.4 a quote states the **loyalty points** the order would earn. The points are a whole number. They are computed from the quote, the customer's tier and whether the promo code earned its rate on the quote. The sales department approved the rules below; the engine, `OrderFlow.Domain.Loyalty`, is to be implemented.

## Inputs and result

- the **quote** of the intended order, as the quote engine computed it; the net amount is what the points are earned on;
- the customer's **tier**: Regular or VIP;
- whether the **promo code earned its rate** on this quote.

The result is the number of points, a whole number, never negative.

## Parameters

| Parameter | Meaning | Default |
|---|---|---|
| PointsStep | The amount of net value that earns one point | 10.00 |
| VipMultiplier | How many times the points a VIP customer earns | 2 |
| MaxPoints | The most points one order can earn | 500 |

## Rules

**L1. Points on the net amount.** One point is earned for every full PointsStep of the net amount; the remainder earns nothing. With the default step, a net amount of 10.00 earns one point, 19.99 earns one point, 9.99 earns none.

**L2. VIP.** A VIP customer earns VipMultiplier times the points of rule L1.

**L3. One benefit at a time.** An order on which the promo code earned its rate earns no points.

**L4. The cap.** The points of one order are at most MaxPoints. The cap applies after the multiplier.

**L5. Nothing from nothing.** The empty quote earns no points. The net amount of a quote is never negative; a negative net amount is an error of the caller, not an order that earns no points.

## Examples (home-market defaults)

| Quote | Tier | Code counted | Points | Because |
|---|---|---|---|---|
| Example 1 of the quote policy, net 1,020.00 | Regular | yes | 0 | L3: the code earned its rate |
| The same order without the code, net 1,080.00 | Regular | no | 108 | 1,080.00 / 10.00 = 108 full steps |
| Example 2 of the quote policy, net 4,171.36 | VIP | no | 500 | 417 full steps × 2 = 834, capped at 500 |
| A stapler at 12.90, net 12.90 | Regular | no | 1 | one full step; the remainder earns nothing |

## Suggested shape

```csharp
public sealed class LoyaltyRules
{
    public decimal PointsStep { get; init; } = 10m;
    public int VipMultiplier { get; init; } = 2;
    public int MaxPoints { get; init; } = 500;
}

public static class Loyalty
{
    public static int PointsFor(Quote quote, CustomerTier tier, bool promoApplied, LoyaltyRules rules);
}
```
