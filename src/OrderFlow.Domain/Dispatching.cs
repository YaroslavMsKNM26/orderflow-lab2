namespace OrderFlow.Domain;

/// <summary>What the dispatch policy decides for one order at one moment: the whole plan, compared as one value.</summary>
public readonly record struct DispatchPlan(int Parcels, string ServiceLevel, DateOnly CollectionDay, DateOnly PromisedDelivery);

/// <summary>Monday to Friday arithmetic.</summary>
public static class BusinessDays
{
    public static bool IsBusinessDay(DateOnly day) => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    /// <summary>The first business day after <paramref name="day"/>.</summary>
    public static DateOnly Next(DateOnly day)
    {
        do day = day.AddDays(1);
        while (!IsBusinessDay(day));
        return day;
    }

    /// <summary><paramref name="day"/> moved forward by <paramref name="count"/> business days.</summary>
    public static DateOnly Add(DateOnly day, int count)
    {
        for (int i = 0; i < count; i++)
            day = Next(day);
        return day;
    }
}

/// <summary>Rules D2–D6 of kit/DISPATCH_POLICY.md as pure functions of the order, the time and the rules. No database, no carrier, no clock.</summary>
public static class Dispatching
{
    public const string Standard = "standard";
    public const string Express = "express";

    /// <summary>D2: every started parcel of ParcelSize items counts.</summary>
    public static int Parcels(int items, DispatchRules r) => (items + r.ParcelSize - 1) / r.ParcelSize;

    /// <summary>D3: express for a VIP or for an invoice total over the threshold; otherwise standard.</summary>
    public static string ServiceLevel(CustomerTier tier, decimal invoiceTotal, DispatchRules r) =>
        tier == CustomerTier.VIP || invoiceTotal > r.ExpressThreshold ? Express : Standard;

    /// <summary>D5: a delivery outside the home country.</summary>
    public static bool IsInternational(string country, DispatchRules r) =>
        !string.Equals(country, r.HomeCountry, StringComparison.OrdinalIgnoreCase);

    /// <summary>D4: a business day before the cut-off hour is collected the same day; otherwise the next business day.</summary>
    public static DateOnly CollectionDay(DateTime nowUtc, DispatchRules r)
    {
        var today = DateOnly.FromDateTime(nowUtc);
        return BusinessDays.IsBusinessDay(today) && nowUtc.Hour < r.CutOffHour ? today : BusinessDays.Next(today);
    }

    /// <summary>D5: 2 business days standard, 1 express, plus the extra days for an international delivery.</summary>
    public static int TransitDays(string serviceLevel, bool international, DispatchRules r) =>
        (serviceLevel == Express ? r.ExpressTransitDays : r.StandardTransitDays) + (international ? r.InternationalExtraDays : 0);

    /// <summary>D2–D6 together for an order dispatched at <paramref name="nowUtc"/>.</summary>
    public static DispatchPlan Plan(Order order, DateTime nowUtc, DispatchRules r)
    {
        var customer = order.Customer ?? throw new ArgumentException("The order must carry its customer.", nameof(order));
        int parcels = Parcels(order.Lines.Sum(l => l.Quantity), r);
        string service = ServiceLevel(customer.Tier, order.Invoice?.Total ?? 0m, r);
        var collection = CollectionDay(nowUtc, r);
        var promised = BusinessDays.Add(collection, TransitDays(service, IsInternational(customer.Country, r), r));   // D6
        return new DispatchPlan(parcels, service, collection, promised);
    }
}
