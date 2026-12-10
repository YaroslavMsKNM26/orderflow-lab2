# OrderFlow

A small order-and-invoicing service: web interface, REST API, SQLite database. It is the product under test in the laboratory works of the course *Software Testing, Verification, and Validation*. This is release **1.6**.

## Run it

Requirements: .NET SDK 10 (`dotnet --version` should print 10.x).

```
ORDERFLOW_VARIANT=<your number>  dotnet run --project src/OrderFlow.Api
```

On Windows PowerShell:

```
$env:ORDERFLOW_VARIANT = "<your number>"; dotnet run --project src/OrderFlow.Api
```

Then open http://localhost:5000. The API description is at http://localhost:5000/swagger. The variant number is printed in the page footer.

The database is the file `orderflow.db` next to the compiled application (`src/OrderFlow.Api/bin/Debug/net10.0/orderflow.db` when started with `dotnet run`). It is created and filled with demo data on first start. To return to the demo data, log in as the manager and use *Reset demo data* on the Log page, or `POST /api/test/reset`.

With Docker instead of the SDK:

```
docker build -t orderflow .
docker run -p 5000:5000 -e ORDERFLOW_VARIANT=<your number> orderflow
```

## Test it

```
dotnet test
```

runs every test project in the solution: the seven smoke tests in `tests/OrderFlow.Smoke`, the domain tests in `tests/OrderFlow.Domain.Tests`, the three suites over the quote engine in `tests/OrderFlow.Quote.SuiteA`, `SuiteB` and `SuiteC`, and the unit tests of the application layer in `tests/OrderFlow.Application.Tests` (new in 1.5). To run one project only:

```
dotnet test tests/OrderFlow.Domain.Tests
```

`.github/workflows/ci.yml` is the GitHub Actions workflow that runs the same three commands (restore, build, test) on every push and pull request.

## Accounts

| Username | Password | Role |
|---|---|---|
| manager | manager | manager |
| alice | alice | customer (VIP) |
| bob | bob | customer |
| carol | carol | customer |

## What is in the box

- `src/OrderFlow.Api` — web pages and API (ASP.NET Core)
- `src/OrderFlow.Application`, `src/OrderFlow.Domain`, `src/OrderFlow.Infrastructure` — the layers behind it
- `tests/OrderFlow.Smoke` — seven smoke tests through the web host
- `tests/OrderFlow.Domain.Tests` — the unit tests of the domain: the pricing tests, the quote tests, the basket, VAT-scheme and loyalty tests, all reviewed
- `tests/OrderFlow.Application.Tests` — the unit tests of `OrderService` over a fake store, a spy at the mail gateway and a fixed clock (reviewed in 1.6)
- `tests/OrderFlow.Quote.SuiteA`, `SuiteB`, `SuiteC` — three further suites over the quote engine, by three authors (new in 1.4)
- `.github/workflows/ci.yml` — the CI workflow
- `kit/PRODUCT.md` — the product description
- `kit/QUOTE_POLICY.md` — the specification of the quote policy (new in 1.3)
- `kit/LOYALTY_POLICY.md` — the specification of the loyalty points, implemented in 1.5 (`OrderFlow.Domain.Loyalty`)
- `kit/DISPATCH_POLICY.md` — the specification of the dispatch step (new in 1.6)
- `.config/dotnet-tools.json` — the tool manifest: Stryker.NET and ReportGenerator (`dotnet tool restore`)
- `kit/requests.http` — a request notebook for the API
- `kit/templates/` — investigation note, bug report, significance table, PROOF report, dashboard; and the Lab 1 templates

## New in 1.6

**Dispatch.** A paid order is handed to the carrier from the order page or with `POST /api/orders/{id}/dispatch` (manager): the carrier is asked to collect the consignment and answers with a tracking number; the shipment (tracking number, parcels, service level, promised delivery date) is recorded against the order, the order is marked shipped and the customer is e-mailed the tracking number. The rules are in `kit/DISPATCH_POLICY.md`. The paid orders waiting for dispatch are at `GET /api/dispatch/queue`. The carrier's booking service is stood in for by a **sandbox hosted by the application** (`POST /carrier/consignments`; the accepted consignments at `GET /api/carrier/consignments`, manager); `ORDERFLOW_CARRIER_URL` or `Carrier:BaseUrl` points the dispatch step at a real service. The dispatch step is `src/OrderFlow.Infrastructure/DispatchService.cs` and has no tests yet.

The unit tests of `OrderService` were reviewed: the suite in `tests/OrderFlow.Application.Tests` now works over an in-memory fake of the store, a spy at the mail gateway and a clock the test sets; the service is sealed, reads the time from its clock everywhere, and carries no member that exists for a test.

## New in 1.5

Two changes to orders: a **draft expires** thirty days after it was created and cannot be placed any more, and the **confirmation e-mail states the amount due**. The **loyalty points** approved in 1.4 are implemented (`src/OrderFlow.Domain/Loyalty.cs`) and the quote operation returns them (`points` in the response of `POST /api/quote`). The basket states its contract, the VAT schemes honour the contract of their base class, the engine checks its post-conditions in Debug builds, and the quote operation validates the quantity before the basket sees it. The domain test project now holds the reviewed basket, VAT-scheme and loyalty tests next to the pricing and quote tests. The application layer has unit tests for the first time: `tests/OrderFlow.Application.Tests`, seventeen tests over `OrderService` written with Moq; run them with

```
dotnet test tests/OrderFlow.Application.Tests
```

## New in 1.4

The six boundary defects reported against the quote engine are fixed. The engine now charges VAT through the **VAT scheme** of the market (`OrderFlow.Domain.VatScheme` and its subclasses in `src/OrderFlow.Domain/Vat.cs`; `QuoteRules.Vat` replaces `QuoteRules.VatRate`). The **quote operation** is live: `POST /api/quote` takes the lines of an intended order and returns the amounts under the policy; it collects the lines in a `Basket` (`src/OrderFlow.Domain/Basket.cs`). The sales department has approved **loyalty points** for quotes, specified in `kit/LOYALTY_POLICY.md` and not yet implemented. The domain test project now holds the reviewed quote tests next to the pricing tests, and three more suites over the quote engine, written by three colleagues, sit in `tests/OrderFlow.Quote.SuiteA`, `SuiteB` and `SuiteC`; run one with

```
dotnet test tests/OrderFlow.Quote.SuiteA
```

## New in 1.3

The **quote engine**, `OrderFlow.Domain.Quoting`, implements the commercial policy the sales department approved for quotes; the policy is written down in `kit/QUOTE_POLICY.md`. The web page and the API operation that call the engine follow in the next release, so 1.3 has no visible functional change. The domain test project now uses Fluent Assertions and the coverlet collector, and the repository carries a tool manifest with Stryker.NET and ReportGenerator:

```
dotnet tool restore
dotnet test --collect:"XPlat Code Coverage"
dotnet reportgenerator -reports:"**/coverage.cobertura.xml" -targetdir:coverage-report
cd tests/OrderFlow.Domain.Tests && dotnet stryker
```

Release 1.2 added `tests/OrderFlow.Domain.Tests` and the completed CI workflow. Release 1.1 added the Outbox page and `GET /api/outbox`, the request log with error ids and `GET /api/log`, `POST /api/test/reset` and the *Reset demo data* button, the Support inbox (manager) and five more demo orders. See `kit/PRODUCT.md`.
