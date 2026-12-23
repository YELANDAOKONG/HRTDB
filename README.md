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
| `HRTDB` | Umbrella package referencing the domain, persistence, and cryptography libraries. |
| `HRTDB.Domain` | Core domain models, medication catalog, unit conversions, and serialization settings. |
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

Reference the `HRTDB` aggregate project to pull in all components, or reference `HRTDB.Domain`, `HRTDB.Entities`, or `HRTDB.Cryptography` individually depending on what your application needs.

When using `HRTDB.Entities`, supply your own `DbContextOptions` and SQLite connection string when configuring `HrtDbContext`.
