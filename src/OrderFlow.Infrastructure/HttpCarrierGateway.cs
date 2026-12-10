using System.Net.Http.Json;
using OrderFlow.Application;

namespace OrderFlow.Infrastructure;

/// <summary>The adapter to the carrier's booking service: the only class that knows the wire format of the sandbox.</summary>
public sealed class HttpCarrierGateway(HttpClient http) : ICarrierGateway
{
    private sealed record Request(string Reference, int Parcels, string Service, string Name, string Address);

    public async Task<CarrierBooking> BookAsync(CarrierConsignment c, CancellationToken ct = default)
    {
        var response = await http.PostAsJsonAsync("consignments", new Request(c.Reference, c.Parcels, c.ServiceLevel, c.Name, c.Address), ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CarrierBooking>(ct)
               ?? throw new InvalidOperationException("The carrier returned no booking.");
    }
}
