using System.Collections.Concurrent;
using OrderFlow.Application;

namespace OrderFlow.Api;

/// <summary>A consignment the carrier sandbox has accepted.</summary>
public sealed record Consignment(string TrackingNumber, string Reference, int Parcels, string Service, string Name, string Address,
    DateTime BookedAtUtc);

public sealed record ConsignmentRequest(string Reference, int Parcels, string Service, string Name, string Address);

/// <summary>
/// Release 1.6: a stand-in for the carrier's booking service, hosted by the application itself so that the product runs
/// without an account at the carrier. In production the dispatch step is pointed at the carrier's real service (Carrier:BaseUrl).
/// </summary>
public sealed class CarrierSandbox(IClock clock)
{
    private readonly ConcurrentQueue<Consignment> _booked = new();
    private int _seq;

    public Consignment Book(ConsignmentRequest req)
    {
        var now = clock.UtcNow;
        var tracking = $"NP{now:yyMMdd}{Interlocked.Increment(ref _seq):D6}";
        var c = new Consignment(tracking, req.Reference, req.Parcels, req.Service, req.Name, req.Address, now);
        _booked.Enqueue(c);
        while (_booked.Count > 500 && _booked.TryDequeue(out _)) { }
        return c;
    }

    public IReadOnlyList<Consignment> Snapshot() => _booked.Reverse().ToList();

    public void Clear() { while (_booked.TryDequeue(out _)) { } }
}

public static class CarrierEndpoints
{
    public static void MapCarrierSandbox(this WebApplication app)
    {
        var carrier = app.MapGroup("/carrier").WithTags("Carrier sandbox");

        carrier.MapPost("/consignments", (ConsignmentRequest req, CarrierSandbox sandbox) =>
        {
            if (string.IsNullOrWhiteSpace(req.Reference) || req.Parcels < 1)
                return Results.Json(new { error = "A reference and at least one parcel are required." }, statusCode: 400);
            var c = sandbox.Book(req);
            return Results.Created($"/carrier/consignments/{c.TrackingNumber}", c);
        }).AllowAnonymous().WithSummary("Book a consignment with the carrier sandbox (what the carrier's service would do)");

        carrier.MapGet("/consignments/{tracking}", (string tracking, CarrierSandbox sandbox) =>
        {
            var c = sandbox.Snapshot().FirstOrDefault(x => x.TrackingNumber == tracking);
            return c is null ? Results.Json(new { error = "Unknown tracking number." }, statusCode: 404) : Results.Ok(c);
        }).AllowAnonymous().WithSummary("Look a consignment up by its tracking number");
    }
}
