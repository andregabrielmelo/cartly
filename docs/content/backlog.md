---
title: "Backlog"
weight: 6
---

# Backlog

Ideas for after Milestone 2 of the [roadmap]({{< relref "roadmap" >}}). Nothing here is planned yet.

## TODO: lists from receipts and invoices (needs more planning)

Build a completed list, with prices, from what was actually bought. Options:

- **The NFC-e QR code** on Brazilian receipts, which links to the SEFAZ page with structured items, quantities and prices. The best fit for Brazil.
- **OCR or LLM extraction** from a photo of the receipt.
- **Importing PDF invoices** from online orders.

It needs file storage and background jobs, which this base doesn't have; copy both from the full template, [dotnet-angular-aspire-template](https://github.com/andregabrielmelo/dotnet-angular-aspire-template) (S3 with Garage locally, and Hangfire). Open questions: matching receipt lines to existing items, normalizing units, a review step before the import, and privacy.

## Other ideas

- Transferring a list's ownership, and modeling who paid (splitting costs).
- Recurring and template lists, and sorting by a store's route.
- Item photos, notifications, and a PWA with offline sync.
- Pantry tracking, barcodes, recipe import.
- Public read-only links, and CSV export.
