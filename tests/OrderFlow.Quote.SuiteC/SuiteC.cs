using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace OrderFlow.Quote.SuiteC;

// Suite C over the quote engine. Written by a colleague from the QA side, who tests "what the customer sees":
// every test logs in, posts an intended order to POST /api/quote and reads the amounts back. Every test is green
// on release 1.4 as shipped. The expected amounts use the home-market defaults of the policy.

public sealed class OrderFlowFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"orderflow-suitec-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("OrderFlow:DatabasePath", _dbPath);
        builder.UseEnvironment("Development");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { File.Delete(_dbPath); } catch { /* best effort */ }
    }
}

public class SuiteC_EndToEndTests : IClassFixture<OrderFlowFactory>
{
    private readonly OrderFlowFactory _factory;

    public SuiteC_EndToEndTests(OrderFlowFactory factory) => _factory = factory;

    // Catalogue ids of the demo data: 1 Paper clip 0.10, 6 Stapler 12.90, 8 Desk lamp 45.00, 10 Office chair 189.00, 12 Standing desk 499.00.
    private static readonly object[] Example1Lines =
        [new { productId = 12, quantity = 2 }, new { productId = 10, quantity = 1 }, new { productId = 6, quantity = 1 }, new { productId = 1, quantity = 1 }];

    private async Task<HttpClient> LoggedInAsync(string user)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { username = user, password = user });
        login.EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<JsonElement> QuoteAsync(HttpClient client, string? promoCode, object[] lines)
    {
        var response = await client.PostAsJsonAsync("/api/quote", new { promoCode, lines });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Bob_is_not_on_his_first_order_so_the_code_does_not_count()
    {
        var client = await LoggedInAsync("bob");

        JsonElement quote = await QuoteAsync(client, "WELCOME", Example1Lines);

        quote.GetProperty("subtotal").GetDecimal().Should().Be(1200.00m);
        quote.GetProperty("discount").GetDecimal().Should().Be(120.00m, "10 % for the band; the code needs a first order or a VIP");
        quote.GetProperty("shipping").GetDecimal().Should().Be(50.00m);
        quote.GetProperty("total").GetDecimal().Should().Be(1356.00m);
    }

    [Fact]
    public async Task Alice_is_a_VIP_so_the_code_counts_on_any_order()
    {
        var client = await LoggedInAsync("alice");

        JsonElement quote = await QuoteAsync(client, "welcome", Example1Lines);

        quote.GetProperty("discount").GetDecimal().Should().Be(240.00m, "15 % for the VIP band rate and 5 % for the code");
        quote.GetProperty("total").GetDecimal().Should().Be(1212.00m);
    }

    [Fact]
    public async Task A_large_VIP_order_ships_free_in_three_parcels()
    {
        var client = await LoggedInAsync("alice");

        JsonElement quote = await QuoteAsync(client, null, [new { productId = 8, quantity = 58 }]);

        quote.GetProperty("subtotal").GetDecimal().Should().Be(2610.00m);
        quote.GetProperty("discount").GetDecimal().Should().Be(391.50m);
        quote.GetProperty("parcels").GetInt32().Should().Be(3);
        quote.GetProperty("shipping").GetDecimal().Should().Be(0m);
        quote.GetProperty("total").GetDecimal().Should().Be(2662.20m);
    }

    [Fact]
    public async Task An_empty_basket_quotes_zero()
    {
        var client = await LoggedInAsync("carol");

        JsonElement quote = await QuoteAsync(client, "WELCOME", []);

        quote.GetProperty("total").GetDecimal().Should().Be(0m);
        quote.GetProperty("parcels").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task A_quantity_of_zero_is_refused_and_the_message_names_the_product()
    {
        var client = await LoggedInAsync("bob");

        var response = await client.PostAsJsonAsync("/api/quote", new { lines = new[] { new { productId = 6, quantity = 0 } } });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("error").GetString().Should().Contain("Stapler");
    }

    [Fact]
    public async Task An_unknown_product_is_not_found()
    {
        var client = await LoggedInAsync("bob");

        var response = await client.PostAsJsonAsync("/api/quote", new { lines = new[] { new { productId = 999, quantity = 1 } } });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_quote_needs_a_login()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/quote", new { lines = Example1Lines });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
