namespace OrderFlow.Domain;

/// <summary>Parameters of the dispatch policy (release 1.6; kit/DISPATCH_POLICY.md). The defaults are the home market's.</summary>
public sealed class DispatchRules
{
    /// <summary>Items per parcel (the quote policy's parcel size).</summary>
    public int ParcelSize { get; init; } = 20;
    /// <summary>The carrier collects at this hour (UTC) on business days; an order dispatched later waits for the next collection.</summary>
    public int CutOffHour { get; init; } = 14;
    /// <summary>An invoice total above this amount travels express.</summary>
    public decimal ExpressThreshold { get; init; } = 2000m;
    public int StandardTransitDays { get; init; } = 2;
    public int ExpressTransitDays { get; init; } = 1;
    /// <summary>Business days added for a delivery outside the home country.</summary>
    public int InternationalExtraDays { get; init; } = 3;
    public string HomeCountry { get; init; } = "Ukraine";
}
