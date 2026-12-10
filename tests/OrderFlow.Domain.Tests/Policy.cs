using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>Quote policy parameters of variant 11: promo minimum M = 100.00, parcel size P = 25, free shipping over F = 2,000.00.</summary>
public static class Policy
{
    public static QuoteRules Rules => new() { PromoMinimum = 100m, ParcelSize = 25, FreeShippingThreshold = 2000m };
}
