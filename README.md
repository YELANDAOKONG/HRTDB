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
| `HRTDB` | Umbrella package referencing the domain, catalog, persistence, estimation, and cryptography libraries. |
| `HRTDB.Domain` | Core domain models, medication substance definitions, unit conversions, and serialization settings. |
| `HRTDB.Catalog` | Offline directory of common HRT products and their labeled strengths. |
| `HRTDB.Estimation` | E2 and total testosterone estimation and calibration, derived free testosterone, oral CPA and BICA concentrations, independent of persistence. |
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

For a standalone administration without a saved product, leave `MedicationId` unset and call `CaptureDirectDose` with either the mass of each ingredient in milligrams or the formulation and actual amount administered. For a gel, match the concentration basis to the weight or volume used; the package size does not determine that amount. Both entry paths retain a snapshot on the same log type without changing the product catalog. Plans and paired patch or implant events still reference a saved product. The [general data protocol draft](Protocols/GeneralDataProtocol.md) specifies how snapshots represent direct logs and inventory lot links.

### Estimating hormone concentrations

Use `HRTDB.Estimation.Core.HormoneEstimator.Run` with one profile's dose snapshots and, optionally, lab reports. Each run requires a body weight, a UTC cutoff (or an offset-bearing instant), and explicit model and calibration choices. Call `At` on the result for exact timestamps; the result is read-only and does not update the database. Concentrations are in pg/mL for E2 and ng/dL for testosterone.

Import `HRTDB.Estimation.Core` for the estimator, request and result. Add the `Calibration`, `Parameters` or `Diagnostics` subnamespace for types you use from those groups.

For E2 and total testosterone, set an explicit endogenous baseline to obtain a total concentration alongside the contribution from recorded doses. Calibration requires a baseline assumption and the ID of the matching total-hormone lab marker. `AmplitudeAndAbsorption` keeps the population absorption rate when samples cannot distinguish kinetics from a change in amplitude. Check dose and lab diagnostics before interpreting a partial estimate. A historical run needs record versions available at its cutoff; the current database does not reconstruct older revisions. A forecast uses known doses only, and wear estimated from a patch plan is flagged.

Model 1.3.0 supports oral cyproterone acetate (CPA) and bicalutamide (BICA) in `HRTDB`, `Oyama`, `Transmtf` and `Kira`. The default `HRTDB` and `Oyama` scale BICA volume by body weight. `Transmtf` and `Kira` use a fixed 50.2 L volume, which can yield substantially higher estimates. See [model comparisons](REFERENCES.md#oral-antiandrogens) for the label data and limitations. Request each compound separately with `EstimationTarget.CyproteroneAcetate` or `EstimationTarget.Bicalutamide`. Both use the recorded compound mass in mg and return ng/mL. Choose `CalibrationMethod.None`, omit the lab marker, and omit the baseline or set it to zero. With complete history, the total equals the modeled drug contribution. These curves estimate drug exposure independently of E2 and T. They do not predict testosterone suppression.

For total testosterone results, `result.FreeTestosteroneAt(at)` returns calculated free testosterone in ng/dL. An absent baseline or incomplete history yields `null`. Use `EstimationResult.FreeTestosterone(totalNgPerDl, shbgNmolPerL, albuminGPerDl)` for a measured total. Both methods default to SHBG of 30 nmol/L and albumin of 4.3 g/dL. Supply measured values to override these assumptions.

Select population priors independently of the model and calibration with `EstimationRequest.ParameterSetId`, for example `"Kira"`. See `HRTDB.Estimation.Parameters.ParameterCatalog.AvailableSets` for the registered IDs. Omitting the selection uses the `HRTDB` baseline. There is no fallback to another set or model when the selected set does not cover a preparation. The result reports `ParameterSet` metadata and `AppliedParameters` per modeled ingredient, including resolved rates, exposure adjustments, and patch or gel inputs. Run-wide amplitude is reported separately.

When upgrading, keep the parameter set ID and remove assignments to `ParameterSetVersion` and reads of the result's `ParameterVersion` or `ParameterSet.Version`. The `HRTDB` baseline now uses Kira's hold-time fractions for sublingual E2 only; the other kinetics and sublingual EV are unchanged. Existing E2 logs do not need to be edited, but their estimated curves can change.

`EstimationRequest.RouteAdjustments` applies source-labeled, run-local changes before calibration. `CalibrationOptions` controls bounds, robust error scale, and evidence gates. Neither changes the selected parameter set. `AbsorptionEvidence` explains why an absorption fit was or was not identified. Experimental EU depots and uncertain sublingual or layered gel exposures still return curves with dose diagnostics; these warnings are distinct from incomplete history.

These models are not intended for dosing decisions. See [pharmacokinetic references](REFERENCES.md#pharmacokinetic-estimation) for formulation coverage and known discrepancies with measured data.

### Saved preferences and custom estimators

Use one active `EstimationPreference` per profile and target. Pass the selected `PersonalPkModel` revision if the preference pins one. Omit the model argument for a population estimate. Both medication products and direct ingredient logs are supported.

```csharp
var input = new ConcentrationInput(cutoff, weight, logs, reports);
var result = HormoneEstimator.Engine.Run(preference, input, selectedRevision);
```

Register a dictionary of algorithm IDs and functions with `EstimationEngine` to define a family of estimators with your own input and output types. The engine validates the preference and selected revision before dispatch. Algorithms interpret their own typed settings. The [data protocol](Protocols/GeneralDataProtocol.md) supports exchanging an external configuration even on a client that cannot run it.

The built-in engine uses the names of `EstimationTarget`, `EstimationModel` and `CalibrationMethod` cases as wire IDs (for example `CyproteroneAcetate`, `DualDepot` and `None`), plus a catalog ID such as `Oyama`. It rejects unknown settings, incorrect types and mismatched units. All built-in settings are decimal. Omitted units imply the units below.

| Scope | Setting | Unit |
| --- | --- | --- |
| Preference | `Baseline`, `MinimumDrugContribution` | Output unit (pg/mL for E2, ng/dL for T, ng/mL for CPA and BICA) |
| Testosterone preference | `Shbg`, `Albumin` | nmol/L and g/dL respectively |
| Preference | `SampleClusterHours` | h |
| Preference | `MaximumAmplitudeFold`, `MaximumAbsorptionFold`, `LogResidualScale`, `MinimumAbsorptionClusters` (integer) | 1 |
| Route adjustment | `AbsorptionRateMultiplier`, `HydrolysisRateMultiplier`, `EliminationRateMultiplier`, `ExposureMultiplier`, `GelPenetrationMultiplier`, `GelSurfaceLossMultiplier`, `FastFraction` | 1 |

A product-specific adjustment replaces the general adjustment for its compound and route. Direct logs use the general adjustment. Stored fit parameters and observations are historical evidence. Only explicit adjustments affect a run before calibration. To change a fitted revision, create another revision in the same series and update the preference.

## License

Copyright (c) 2026 YELANDAOKONG.

HRTDB's original code is licensed under the [MIT License](LICENSE). This license does not grant rights to third-party dependencies or materials cited in [REFERENCES.md](REFERENCES.md); check their applicable terms separately.
