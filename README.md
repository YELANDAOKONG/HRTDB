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
| `HRTDB.Cryptography.Web` | Browser WASM exports for key derivation, layered and storage encryption, hybrid signatures and key exchange. |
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

### Browser WASM

Publish with the .NET 10 SDK and run the smoke test with Node.js 24.

```sh
dotnet publish HRTDB.Cryptography.Web -c Release
node HRTDB.Cryptography.Web/tests/smoke.mjs
```

Serve the complete `HRTDB.Cryptography.Web/bin/Release/net10.0/publish/wwwroot` directory. The module uses the prebuilt WASM interpreter with AOT disabled. Import it in a module worker because the calls are synchronous.

```js
import { Cryptography } from './main.mjs'

const key = Cryptography.GenerateLayeredKey()
const ciphertext = Cryptography.Encrypt(key, plaintext, associatedData)
```

Pass bytes as `Uint8Array` and use an empty array for an unused domain or associated data. Key pair generators return runtime handles. Call `ExportPublicKey(pair)` for public bytes and `pair.dispose()` when finished. `Encapsulate(publicKey, domain)` returns `[encapsulation, sharedKey]`. Only send the encapsulation to the recipient.

### Integration

Reference the `HRTDB` aggregate project to pull in all components, or reference `HRTDB.Catalog` and other component projects individually as needed.

When using `HRTDB.Entities`, supply your own `DbContextOptions` and SQLite connection string when configuring `HrtDbContext`.

### Built-in medication products

Use `HRTDB.Catalog.BuiltInMedicationCatalog.Search("补佳乐")` to list matching products and strengths. Use `Find("progynova-1-mg")` if you know the product's stable catalog code. Call `CreateMedication(profileId)` on the selected preset to get an editable `Medication` with a new record ID for that profile. Save it through the same path as a custom product; the catalog does not seed the database.

Each preset cites a product label and its market. Strengths describe the preparation and are not dosing recommendations. See [references](REFERENCES.md#built-in-product-catalog) for the selection criteria.

### Recording medication administrations

Use a fresh SQLite database for this draft. The new relational layout and C# exchange objects are breaking changes. Back up existing records separately before testing. No migration or legacy reader is included.

A `DoseDefinition` has exactly one source. Supply a saved product ID, direct ingredient masses in mg, a formulation with a compatible preparation quantity, or the content of one patch or implant. Device content may omit the loaded mass. A daily release rate and a loaded mass describe different quantities. Set `StartEventId` on removal to identify the individual application or insertion.

`MedicationLog.RecordAdministration(definition, product)` captures actual use. Pass the product only for a saved medication. The context also captures product snapshots for logs entered with `MedicationId`, `Dose`, `DoseUnit`, and `Route`. Quantity corrections use the saved formulation and conversion factors. A completed dose can reference an inventory lot of the same profile and medication. Record stock changes separately.

`AdministrationDetails` holds the site and route-specific facts. Omit unknown details such as gel site or sublingual duration. A model that needs missing information reports a dose diagnostic. The identifiers `BodyRegion`, `VehicleType`, `PreparationForm`, and `TopicalProduct` accept case-sensitive custom values. Keep display text separate. For example, use `new AdministrationSite(BodyRegion.UpperArm, Laterality.Left)` or a namespaced ID such as `new BodyRegion("example.site")`.

### Templates and plans

Use `MedicationTemplate.CreatePlanDose()` to copy a reusable definition. Calendar rules use UTC time, a day interval and optional weekdays. Fixed intervals use a UTC anchor and a duration of at least one minute. An interval can produce several occurrences on one day.

```csharp
var dose = template.CreatePlanDose();
dose.PlanId = plan.Id;
dose.Recurrence = RecurrenceKind.FixedInterval;
dose.AnchorAt = anchor;
dose.Interval = TimeSpan.FromHours(84);
plan.Doses.Add(dose);
```

`MedicationPlan.OccurrencesOn(day)` returns the day's scheduled instants in order. `log.LinkSchedule(occurrence)` retains the planned definition without recording actual use. Set the outcome separately. For a completed dose, record what was actually taken. Changing a template or plan leaves linked historical definitions intact. For saved products the planned definition uses the product ID. Only the actual administration freezes the product name and formulation.

### Laboratory provenance

`LabReport` can retain location, assay method and source kind. Optional `SourceText` and `LabItem.SourceLine` fields contain only text supplied by the caller. No extraction runs automatically. These fields travel with an exported report and may contain personal identifiers.

### Estimating hormone concentrations

Use `HRTDB.Estimation.Core.HormoneEstimator.Run` with one profile's dose snapshots and, optionally, lab reports. Each run requires a body weight, a UTC cutoff (or an offset-bearing instant), and an explicit model. Calibration defaults to None. See [calibration options and limitations](Documents/Calibration.md). Call `At` on the result for exact timestamps; the result is read-only and does not update the database. Concentrations are in pg/mL for E2 and ng/dL for testosterone.

Pass measured weights through `WeightHistory` on `EstimationRequest` or `ConcentrationInput`. The engine selects the most recent eligible observation at each evaluation instant. A measured weight takes precedence over a log's `BodyWeightKg` at the same instant. Conflicting values from the same source are rejected. Date-only measurements and estimated dose times do not supply weights. The request weight applies before the first eligible observation.

Import `HRTDB.Estimation.Core` for the estimator, request and result. Add the `Calibration`, `Parameters` or `Diagnostics` subnamespace for types you use from those groups.

For E2 and total testosterone, set an explicit endogenous baseline to obtain a total concentration alongside the contribution from recorded doses. Calibration requires a baseline assumption and the ID of the matching total-hormone lab marker. `AmplitudeAndAbsorption` keeps the population absorption rate when samples cannot distinguish kinetics from a change in amplitude. Check dose and lab diagnostics before interpreting a partial estimate. A historical run needs record versions available at its cutoff; the current database does not reconstruct older revisions. A forecast uses known doses only, and wear estimated from a patch plan is flagged.

Model 1.6.0 adds Kira's E2 and testosterone nasal and implant models to the `HRTDB` and `Kira` parameter sets. Nasal doses use the captured active-equivalent mass. An implant requires a known, non-estimated load; its default constant-release duration is 180 days for E2 and about 154 days for testosterone. Override the duration with a `DoseEstimationInput` named `ImplantReleaseHours` for the selected algorithm (`h` or omitted unit). A reliably timed, linked removal known at the cutoff stops delivery without changing the original rate. `AppliedParameters` reports the nominal input rate and modeled delivery duration separately from patch inputs. Recompute estimates and fits affected by these routes. See [nasal and implant parameters](REFERENCES.md#nasal-and-implant-inputs).

Model 1.5.0 uses a patch's recorded release rate in µg/day, preferring the application over the product snapshot. When both rates are absent, an exact load in mg enables first-order absorption and produces a `PatchLoadUsed` diagnostic. For example, a direct Estrana entry can use `Device = new("Estradiol", "E2", .72m)`, `Quantity = 1`, `Unit = MedicationDoseUnit.Patch` and `Route = RouteOfAdministration.TransdermalPatch`. Recompute affected estimates and fits. See [patch parameters](REFERENCES.md#patch-inputs).

In model 1.7.0, a valid linked removal known at `AsOf` takes precedence over planned wear. With neither, the forecast assumes the patch stays on beyond `AsOf`. `PatchWearOpen` flags that assumption and the reported wear duration stays null. For a conservative forecast, set `LimitOpenPatchWearToCutoff` on `EstimationRequest` or `ConcentrationInput`: after `AsOf` only previously delivered exposure is projected, `HasIncompleteHistory` is true and `Total` is null. These are run-time assumptions, not recorded removals or product wear recommendations.

Model 1.4.0 applies Kira’s low-weight correction to estradiol in the `Kira` parameter set only. At each prediction and calibration time the distribution volume uses 45 kg for weights up to 45 kg, blends smoothly to the recorded weight over 45–48 kg and uses the recorded weight from 48 kg onward. Recalculate affected curves and calibration fits when upgrading.

The estimator supports oral cyproterone acetate (CPA) and bicalutamide (BICA) in `HRTDB`, `Oyama`, `Transmtf` and `Kira`. The default `HRTDB` and `Oyama` scale BICA volume by body weight. `Transmtf` and `Kira` use a fixed 50.2 L volume, which can yield substantially higher estimates. See [model comparisons](REFERENCES.md#oral-antiandrogens) for the label data and limitations. Request each compound separately with `EstimationTarget.CyproteroneAcetate` or `EstimationTarget.Bicalutamide`. Both use the recorded compound mass in mg and return ng/mL. Choose `CalibrationMethod.None`, omit the lab marker, and omit the baseline or set it to zero. With complete history, the total equals the modeled drug contribution. These curves estimate drug exposure independently of E2 and T. They do not predict testosterone suppression.

For total testosterone results, `result.FreeTestosteroneAt(at)` returns calculated free testosterone in ng/dL. An absent baseline or incomplete history yields `null`. Use `EstimationResult.FreeTestosterone(totalNgPerDl, shbgNmolPerL, albuminGPerDl)` for a measured total. Both methods default to SHBG of 30 nmol/L and albumin of 4.3 g/dL. Supply measured values to override these assumptions.

Select population priors independently of the model and calibration with `EstimationRequest.ParameterSetId`, for example `"Kira"`. See `HRTDB.Estimation.Parameters.ParameterCatalog.AvailableSets` for the registered IDs. Omitting the selection uses the `HRTDB` baseline. There is no fallback to another set or model when the selected set does not cover a preparation. The result reports `ParameterSet` metadata and `AppliedParameters` per modeled ingredient, including resolved rates, exposure adjustments, and patch or gel inputs. Run-wide amplitude is reported separately.

When upgrading, keep the parameter set ID and remove assignments to `ParameterSetVersion` and reads of the result's `ParameterVersion` or `ParameterSet.Version`. Model 1.4.0 interpolates sublingual fractions between presets. Recompute curves and fits for existing E2 and EV records with intermediate durations.

Use `SublingualDetails.Quick`, `.Casual`, `.Standard` or `.Strict` for 2, 5, 10 or 15 minutes, or `new SublingualDetails(7.5m)` for a custom duration. Each stores only `DurationMinutes`. Tiered models use the nearest endpoint outside this range for positive durations. Featherline uses a fixed 8% by default.

`EstimationRequest.RouteAdjustments` applies source-labeled, run-local changes before calibration. `CalibrationOptions` controls bounds, robust error scale, and evidence gates. Neither changes the selected parameter set. `AbsorptionEvidence` explains why an absorption fit was or was not identified. Experimental EU depots and uncertain sublingual or layered gel exposures still return curves with dose diagnostics; these warnings are distinct from incomplete history.

These models are not intended for dosing decisions. See [pharmacokinetic references](REFERENCES.md#pharmacokinetic-estimation) for formulation coverage and known discrepancies with measured data.

### Saved preferences and custom estimators

Use one active `EstimationPreference` per profile and target. Pass the selected `PersonalPkModel` revision if the preference pins one. Omit the model argument for a population estimate. Both medication products and direct ingredient logs are supported.

```csharp
var input = new ConcentrationInput(cutoff, weight, logs, reports);
var result = HormoneEstimator.Engine.Run(preference, input, selectedRevision);
```

Register a dictionary of algorithm IDs and functions with `EstimationEngine` to define a family of estimators with your own input and output types. The engine validates the preference and selected revision before dispatch. Algorithms interpret their own typed settings. The [data protocol](Protocols/GeneralDataProtocol.md) supports exchanging an external configuration even on a client that cannot run it.

The built-in engine uses the names of `EstimationTarget`, `EstimationModel` and `CalibrationMethod` cases as wire IDs (for example `CyproteroneAcetate`, `DualDepot` and `None`), plus a catalog ID such as `Oyama`. It rejects unknown settings, incorrect types and mismatched units. Calibration choices use text, interaction switches use Boolean values, and numeric controls use decimals. The [protocol](Protocols/GeneralDataProtocol.md#built-in-calibration-200) lists all setting names and defaults. Omitted units imply the units below.

| Scope | Setting | Unit |
| --- | --- | --- |
| Preference | `Baseline`, `MinimumDrugContribution` | Output unit (pg/mL for E2, ng/dL for T, ng/mL for CPA and BICA) |
| Testosterone preference | `Shbg`, `Albumin` | nmol/L and g/dL respectively |
| Preference | `SampleClusterHours` | h |
| Preference | `MaximumAmplitudeFold`, `MaximumAbsorptionFold`, `LogResidualScale`, `MinimumAbsorptionClusters` (integer) | 1 |
| Route adjustment | `AbsorptionRateMultiplier`, `HydrolysisRateMultiplier`, `EliminationRateMultiplier`, `ExposureMultiplier`, `GelPenetrationMultiplier`, `GelSurfaceLossMultiplier`, `FastFraction` | 1 |

The built-in sublingual model recognizes a unitless `FastFraction` in `MedicationLog.EstimationInputs` for the selected algorithm ID. A matching single-dose value takes precedence over the personal route adjustment, followed by the duration-based value. The Kira and Transmtf layered gel models apply their reference co-application factors. Unrecognized optional modifiers retain the base calculation and produce diagnostics. Missing required information and known incompatible formulations can still prevent a dose from being modeled.

A product-specific adjustment replaces the general adjustment for its compound and route. Direct logs use the general adjustment. Stored fit parameters and observations are historical evidence. Only explicit adjustments affect a run before calibration. To change a fitted revision, create another revision in the same series and update the preference.

Each `PkParameter` stores a scalar, column vector, or matrix. `Values` uses zero-based row and column coordinates. Supply a single timeless frame or a series of complete frames with UTC timestamps. Each coordinate occurs once per frame. The engine does not interpret arbitrary fitted parameter names as executable settings.

## License

Copyright (c) 2026 YELANDAOKONG.

HRTDB's original code is licensed under the [MIT License](LICENSE). This license does not grant rights to third-party dependencies or materials cited in [REFERENCES.md](REFERENCES.md); check their applicable terms separately.
