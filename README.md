# HRTDB

**HRTDB** is a .NET library for modeling, storing, and protecting personal hormone replacement therapy (HRT) records. It provides structured domain models, an Entity Framework Core persistence layer, and built-in cryptographic primitives so applications can manage sensitive health data cleanly and securely.

> **Note:** HRTDB is a reusable library, not a standalone application.

## Features

- **Comprehensive Health Modeling** — Covers profiles, medications and dosing plans, inventory lots, lab reports, measurements, symptoms, journals, medical events, attachments, and pharmacokinetic models.
- **Built-in Conversions & Snapshots** — Supports dose, lab unit, and measurement conversions, while preserving historical dose snapshots in medication logs.
- **Flexible Persistence** — Integrates with Entity Framework Core and SQLite, along with ready-to-use JSON/BSON serialization helpers.
- **Defense-in-Depth Cryptography** — Offers hybrid post-quantum key exchange and signatures, authenticated layered encryption, and length-preserving storage encryption powered by Bouncy Castle.

## Repository Structure

| Project | Description |
| --- | --- |
| `HRTDB` | Umbrella package referencing the domain, catalog, persistence, and cryptography libraries. |
| `HRTDB.Domain` | Core domain models, medication substance definitions, unit conversions, and serialization settings. |
| `HRTDB.Catalog` | Offline directory of common HRT products and their labeled strengths. |
| `HRTDB.Entities` | Entity Framework Core mappings, SQLite integration, and `HrtDbContext`. |
| `HRTDB.Cryptography` | Hybrid cryptography and encryption primitives built on Bouncy Castle. |
| `HRTDB.Cryptography.Tests` | Unit tests for cryptographic algorithms, encodings, and key generation. |

## Getting Started

### Prerequisites

- [.NET SDK 10.0](https://dotnet.microsoft.com/download) or later

### Build & Test

From the repository root:

```sh
dotnet build HRTDB.sln
dotnet test HRTDB.sln
```

### Integration

Reference the `HRTDB` aggregate project to pull in all components, or reference `HRTDB.Catalog` and other component projects individually as needed.

When using `HRTDB.Entities`, supply your own `DbContextOptions` and SQLite connection string when configuring `HrtDbContext`.

### Built-in medication products

Use `HRTDB.Catalog.BuiltInMedicationCatalog.Search("补佳乐")` to list matching products and strengths. Use `Find("progynova-1-mg")` if you know the product's stable catalog code. Call `CreateMedication(profileId)` on the selected preset to get an editable `Medication` with a new record ID for that profile. Save it through the same path as a custom product; the catalog does not seed the database.

Each preset cites a product label and its market. Strengths describe the preparation and are not dosing recommendations. See [references](REFERENCES.md#built-in-product-catalog) for the selection criteria.

### Recording medication administrations

For a saved product, set the log's `MedicationId`, actual `Route`, `Dose`, and `DoseUnit`; `HrtDbContext` captures the product's formulation in the dose snapshot. Completed gel administrations require an application site, and completed sublingual administrations require a positive duration. A label's `ProductCode` and an inventory lot's `BatchNumber` are optional and separate from the internal record ID.

For a completed dose, patch application, or implant insertion, optionally set `InventoryLotId` to an inventory lot belonging to the same profile and medication. The link records which lot was used, even if that lot has no batch number; stock changes must be recorded separately. Removal events refer to the original application or insertion rather than carrying their own lot link.

For a standalone administration without a saved product, leave `MedicationId` unset and call `CaptureDirectDose` with either the mass of each ingredient in milligrams or the formulation and actual amount administered. For a gel, match the concentration basis to the weight or volume used; the package size does not determine that amount. Both entry paths retain a snapshot on the same log type without changing the product catalog. Plans and paired patch or implant events still reference a saved product. The existing general data protocol does not represent product-free logs or inventory lot links.
