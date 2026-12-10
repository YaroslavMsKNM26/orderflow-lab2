# Dispatch policy (release 1.6)

The warehouse hands paid orders to the carrier. The rules below are what the dispatch step implements; the three parameters
H, E and X are fixed per installation (the build variant) and printed in the table at the end.

**D1. What can be dispatched.** Only a *paid* order can be dispatched, and only once. A draft, placed, shipped or cancelled
order is refused with a message that says why. A paid order that was handed over without the carrier (*collected*) is marked
shipped the old way and is not dispatched.

**D2. Parcels.** The consignment has ⌈items / P⌉ parcels, where *items* is the sum of the quantities of the order's lines and
P = 20 (the parcel size of the quote policy). An order of 20 items is one parcel; 21 items are two.

**D3. Service level.** The consignment travels *express* when the customer is VIP, or when the invoice total is *over* E;
otherwise *standard*.

**D4. Collection.** The carrier collects on business days (Monday to Friday) at H:00 UTC. An order dispatched on a business
day before H:00 is collected the same day; an order dispatched at H:00 or later, or on a Saturday or Sunday, is collected on
the next business day.

**D5. Transit.** Standard delivery takes 2 business days from the collection day, express 1. A delivery outside the home
country (the customer's country is not Ukraine) takes X business days more.

**D6. Promised delivery date.** The collection day plus the transit days, counting business days only. A consignment
collected on a Friday with two days of transit is promised for the Tuesday.

**D7. What happens on dispatch.** The carrier is asked to collect the consignment (reference = the order number, the parcels,
the service level, the customer's name and address) and answers with a *tracking number*. The shipment is recorded against
the order (tracking number, parcels, service level, time of dispatch, promised date), the order is marked shipped at that
time, and the customer is sent an e-mail with the tracking number and the promised date.

The dispatch step is at `POST /api/orders/{id}/dispatch` (manager) and on the order page. The paid orders waiting for dispatch
are at `GET /api/dispatch/queue`, oldest payment first. The carrier's booking service is replaced in this release by a
sandbox hosted by the application itself (`POST /carrier/consignments`); the consignments it accepted are listed at
`GET /api/carrier/consignments` (manager).

## Parameters by variant

H = 12 + ((N − 1) mod 5); E = 1,500 + 500 · (⌊(N − 1) / 5⌋ mod 3); X = 2 + ⌊(N − 1) / 15⌋.

| Variant | H | E | X | Variant | H | E | X | Variant | H | E | X |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 12 | 1,500 | 2 | 11 | 12 | 2,500 | 2 | 21 | 12 | 2,000 | 3 |
| 2 | 13 | 1,500 | 2 | 12 | 13 | 2,500 | 2 | 22 | 13 | 2,000 | 3 |
| 3 | 14 | 1,500 | 2 | 13 | 14 | 2,500 | 2 | 23 | 14 | 2,000 | 3 |
| 4 | 15 | 1,500 | 2 | 14 | 15 | 2,500 | 2 | 24 | 15 | 2,000 | 3 |
| 5 | 16 | 1,500 | 2 | 15 | 16 | 2,500 | 2 | 25 | 16 | 2,000 | 3 |
| 6 | 12 | 2,000 | 2 | 16 | 12 | 1,500 | 3 | 26 | 12 | 2,500 | 3 |
| 7 | 13 | 2,000 | 2 | 17 | 13 | 1,500 | 3 | 27 | 13 | 2,500 | 3 |
| 8 | 14 | 2,000 | 2 | 18 | 14 | 1,500 | 3 | 28 | 14 | 2,500 | 3 |
| 9 | 15 | 2,000 | 2 | 19 | 15 | 1,500 | 3 | 29 | 15 | 2,500 | 3 |
| 10 | 16 | 2,000 | 2 | 20 | 16 | 1,500 | 3 | 30 | 16 | 2,500 | 3 |

In code the parameters are `OrderFlow.Domain.DispatchRules` (`CutOffHour`, `ExpressThreshold`, `InternationalExtraDays`),
built from the variant by `VariantOptions.DispatchRulesFor(N)`.
