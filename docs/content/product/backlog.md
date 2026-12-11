---
title: "Backlog"
weight: 20
aliases:
  - "/backlog/"
---

# Backlog

Ideas for after Milestone 2 of the [roadmap]({{< relref "product/roadmap" >}}). Nothing here is planned yet.

## TODO: lists from receipts and invoices (needs more planning)

Build a completed list, with prices, from what was actually bought. Options:

- **The NFC-e QR code** on Brazilian receipts, which links to the SEFAZ page with structured items, quantities and prices. The best fit for Brazil.
- **OCR or LLM extraction** from a photo of the receipt.
- **Importing PDF invoices** from online orders.

It needs file storage and background jobs, which this base doesn't have; copy both from the full template, [dotnet-angular-aspire-template](https://github.com/andregabrielmelo/dotnet-angular-aspire-template) (S3 with Garage locally, and Hangfire). Open questions: matching receipt lines to existing items, normalizing units, a review step before the import, and privacy.

## Removed to keep the first version simple

The first version of the shopping list had these, and the simple list left them out (KISS, YAGNI). Each can come back when a real need for it shows up; the git history has the earlier implementation.

- **A budget** per list, with a warning near and over it.
- **Completing a trip:** the day it was shopped, items in the cart become bought and the rest not bought, the ones not found carried to a new list, corrections to prices afterwards, and reopening.
- **The history** of completed trips, with what was spent.
- **Archiving** a list and restoring it.
- **Shop again:** a new list copied from an old one.
- **Changing a list's currency.** Each list already has its own (BRL, USD or EUR), chosen when it's created and fixed from then on; changing it later would have to decide what happens to the prices already on it.
- **Categories** (Produce, Dairy…) and grouping the list by them in store order.
- **Reordering** items by hand.
- **Editor and Viewer roles**, and changing a member's role.
- **A mine/shared filter** on the lists page.
- **Price per kilogram, liter or piece** (units with a dimension), for comparing prices.
- **A price for the whole line** ("3 for R$ 10"), next to the price per unit.
- **Unit prices more precise than the currency** (NF-e allows up to 10 decimals in `vUnCom`), so a typed line total always comes back exactly instead of differing by a minor unit. Model it as a type of its own (`UnitPrice` or `Rate`), never by loosening `Money`, which stays exact to the currency's minor units (Fowler's Money: the two behave differently under arithmetic).
- **More currencies and units:** currencies with other minor units (JPY with 0, KWD with 3) and US customary units (lb, oz, fl oz), once someone needs them.
- **Regional preferences:** a locale and a measurement system per user (which units to suggest and how to show them), never a different meaning for a unit.

## Other ideas

- Transferring a list's ownership, and modeling who paid (splitting costs). Splitting a total uses `Money.Allocate(ratios)` (Fowler's `allocate`), which hands out the leftover minor units so the parts always add up to the total, instead of multiplying and losing a cent. Add it with this feature, not before.
- Recurring and template lists, and sorting by a store's route.
- Item photos, notifications, and a PWA with offline sync.
- Pantry tracking, barcodes, recipe import.
- Public read-only links, and CSV export.
