# HRTDB General Data Protocol

## Supported versions

This draft supports only the versions listed below. Snapshot and envelope versions evolve independently.

| Member | Supported version |
| --- | --- |
| `GeneralVersion` (snapshot) | `0.0.0.0` |
| `EnvelopeVersion` (encrypted envelope) | `0.0.0.0` |

Validate the complete schema below. Earlier draft layouts are outside the scope of this specification.

This specification defines a portable, lossless export of one HRTDB dataset. An export is either a plaintext snapshot or an authenticated encrypted envelope containing that snapshot. JSON, YAML, BSON, and MessagePack represent the same data model. This protocol does not define database restore, merge, or conflict resolution.

For now, HRTDB does not implement its own binary encoding.

A JSON or YAML file contains exactly one root mapping encoded as UTF-8 without a byte order mark. A BSON file contains exactly one BSON document, with no leading or trailing bytes. The root BSON document uses the snapshot or encrypted-envelope shape defined below. For file names, `.json`, `.yaml`, and `.yml` identify JSON or YAML, and `.bson` identifies BSON. BSON strings use UTF-8 as defined by BSON. Reject duplicate BSON field names.

## Document format

- Encode exactly one root mapping as JSON, YAML, BSON, or MessagePack, with no leading or trailing data outside the document except whitespace in JSON/YAML. Use one format throughout a file. The caller can specify the format; for a file, `.json`, `.yaml`, `.yml`, `.bson`, or `.msgpack` can identify it. Do not select an encryption format by trying to decrypt the same input as different formats.
- Member names are case-sensitive PascalCase strings. Mapping order has no meaning. Preserve the order of array elements, especially `InventoryLot.Entries`, whose order determines stock balances.
- Every listed member is required unless marked `?`. Writers omit absent optional members; readers treat explicit `null` as absence only for optional members. Empty arrays, empty strings, zero, and `false` are values, not absence. A missing required value must not be supplied from a model constructor or default initializer.
- Reject unknown members, unknown enum values, duplicate mapping keys, and values of the wrong type. Do not coerce strings to numbers or numbers to enums. A document must match exactly one root shape: the [snapshot](#snapshot) or the [encrypted envelope](#encrypted-envelope).
- YAML is restricted to mappings, sequences, and JSON-compatible scalars. String values must be quoted; mapping keys may be plain or quoted. A quoted scalar value is a string. A plain scalar value must be `true`, `false`, `null`, or a JSON number token; interpret it from the source token rather than the parser's default YAML type resolution. Do not use explicit tags, anchors, aliases, merge keys, or multiple documents. Writers use LF line endings for JSON and YAML.
- MessagePack uses standard maps with UTF-8 string keys, arrays, strings, Boolean, nil, integers, binary64 floating point, and `bin`. Reject non-string keys, invalid UTF-8, extension values (including timestamps), malformed values, and trailing bytes. Do not wrap the document in compression or library-specific type metadata.

### Scalar types

In MessagePack, `Int32` and `Int64` use any MessagePack integer encoding whose value fits the specified signed range. `Double` uses `float64`, not `float32` or integer encodings. `Decimal` uses the same invariant `G29` string as BSON; `Bytes` uses `bin`, not a string or array. UUIDs, enum names, dates, times, durations, and instants are strings. The instant writer uses the BSON UTC spelling with seven fractional digits; the reader accepts the JSON/YAML instant spellings, including valid offsets.

| Type | Representation |
| --- | --- |
| `String` | Unicode string. Preserve its value exactly; do not trim or normalize. BSON string. |
| `Boolean` | `true` or `false`; BSON Boolean. |
| `Int32` | Integer from −2,147,483,648 through 2,147,483,647, written without a fraction or exponent in JSON/YAML; BSON `int32`. |
| `Int64` | Integer from −9,223,372,036,854,775,808 through 9,223,372,036,854,775,807, written without a fraction or exponent in JSON/YAML; BSON `int64`. Parse exactly, without passing through binary floating point. No current snapshot member uses this type. |
| `Decimal` | Finite number representable as `±m × 10⁻ˢ`, where unsigned magnitude `m` fits in 96 bits and integer scale `s` is from 0 through 28. Use a JSON/YAML number token, parsed directly without binary floating point. In BSON, use a string in invariant `G29` decimal format and parse it as a decimal; do not use BSON binary floating point. Preserve numerical value, not spelling or trailing zeros. |
| `Double` | Finite IEEE 754 binary64 number. Emit enough significant digits to round-trip the value; NaN and infinities are invalid. BSON uses `double`. |
| `Uuid` | Hyphenated hexadecimal UUID string in `8-4-4-4-12` form. Write lowercase; accept either hex case and compare by UUID value. BSON also uses a string, not a binary UUID subtype. |
| `Date` | Gregorian date string, `YYYY-MM-DD`, with year 0001–9999 and no time or offset. |
| `Time` | Time-of-day string, `HH:mm:ss.fffffff` (24-hour clock, exactly seven fractional digits, no offset). |
| `TimeSpan` | Invariant .NET constant-format duration string in all formats. Write `[d.]hh:mm:ss[.fffffff]` for positive intervals, omitting zero days and a zero fraction. For example, 84 hours is `"3.12:00:00"`. Each fractional tick is 100 ns. |
| `DateTimeOffset` | Gregorian instant string `YYYY-MM-DDTHH:mm:ss.fffffffZ` in BSON; in JSON/YAML use `YYYY-MM-DDTHH:mm:ss[.fraction]Z`, with one to seven fractional digits when present. Writers emit UTC with `Z`. JSON/YAML readers also accept `±HH:mm` within ±14 hours and normalize to UTC without changing the instant. Both the input time and its UTC equivalent must fall in years 0001–9999. |
| `Bytes` | Canonical standard Base64 string (RFC 4648), with required padding where applicable, zero unused pad bits, and no whitespace in JSON/YAML. BSON uses the BSON binary type with generic subtype `0x00`. Reject noncanonical encodings. |
| Enum name | String matching a token in [Enumerations](#enumerations), including case. BSON uses a string. |
| `Type[]` | Array of non-null elements of the specified type; BSON uses an array. |

Medication log, measurement, journal, and lab collection and report date/time pairs use the UTC date and time when the time is known. A date without a time remains date-only; do not infer midnight. `PlanDose.UtcTime`, recurrence weekdays, and the plan and dose recurrence dates are all interpreted in UTC. The snapshot does not store time zone identifiers.

## Snapshot

| Root member | Type |
| --- | --- |
| `GeneralVersion` | `GeneralVersion` |
| `Profiles` | `Profile[]` |
| `Medications` | `Medication[]` |
| `MedicationLogs` | `MedicationLog[]` |
| `MedicationTemplates` | `MedicationTemplate[]` |
| `MedicationPlans` | `MedicationPlan[]` |
| `InventoryLots` | `InventoryLot[]` |
| `LabMarkers` | `LabMarker[]` |
| `LabReports` | `LabReport[]` |
| `BodyMeasurementRecords` | `BodyMeasurementRecord[]` |
| `GeneralMeasurementRecords` | `GeneralMeasurementRecord[]` |
| `JournalRecords` | `JournalRecord[]` |
| `Milestones` | `Milestone[]` |
| `MedicalEvents` | `MedicalEvent[]` |
| `SymptomDefinitions` | `SymptomDefinition[]` |
| `SymptomRecords` | `SymptomRecord[]` |
| `Attachments` | `Attachment[]` |
| `EstimationPreferences` | `EstimationPreference[]` |
| `PersonalPkModels` | `PersonalPkModel[]` |

An export contains all records in the dataset, including archived records and both built-in and custom lab markers present in the dataset. There may be zero, one, or multiple profiles. Records with a `ProfileId` reference a profile in the same snapshot; the root collections remain flat. Write an empty array for each collection with no records. Partial exports are not defined.

### GeneralVersion

`GeneralVersion` is the complete Domain version object. It contains `Major`, `Minor`, `Patch`, and `Revision` as non-negative `Int32` members, `Type` as a `VersionType` enum name, and the nullable `Tag`, `Hash`, `Build`, and `Comment` string members. Write the four numeric members as integers, not a dotted string. Readers must accept only the snapshot version listed in [Supported versions](#supported-versions). Equality, ordering, and compatibility checks use only `Major`, `Minor`, `Patch`, and `Revision`; metadata does not affect them. `PersonalPkModel.ModelVersion` and `PersonalPkModel.Revision` identify a model, not the export protocol.

### Domain records

The tables below define the wire schema. `Name: Type` is a required member and `Name: Type?` is optional. The tracked records below all include these additional members: `Id: Uuid`, `CreatedAt: DateTimeOffset`, `UpdatedAt: DateTimeOffset`, `ArchivedAt: DateTimeOffset?`. Preserve IDs and timestamps; do not regenerate them on export. The nested value table is not subject to this shared-member rule.

| Tracked record | Additional members |
| --- | --- |
| `Profile` | `DisplayName: String?`, `DateOfBirth: Date?`, `Agab: BiologicalSex?`, `HrtType: HrtType?`, `HrtStartDate: Date?`, `Height: Decimal?`, `HeightUnit: LengthUnit?`, `Weight: Decimal?`, `WeightUnit: MassUnit?`, `Notes: String?` |
| `Medication` | `ProfileId: Uuid`, `GenericName: String`, `BrandName: String?`, `SubstanceCode: String?`, `ProductCode: String?`, `DosageForm: String?`, `PatchReleaseMcgPerDay: Decimal?`, `Category: MedicationCategory`, `CommonRoutes: RouteOfAdministration[]`, `IsCompounded: Boolean`, `CompoundInfo: CompoundInfo?`, `Notes: String?` |
| `MedicationLog` | `ProfileId: Uuid`, `MedicationId: Uuid?`, `InventoryLotId: Uuid?`, `Date: Date`, `Time: Time?`, `IsTimestampEstimated: Boolean`, `EventType: MedicationEventType`, `StartEventId: Uuid?`, `Administration: AdministrationDetails`, `BodyWeightKg: Decimal?`, `EstimationInputs: DoseEstimationInput[]`, `Status: MedicationStatus`, `PlanDoseId: Uuid?`, `ScheduledAt: DateTimeOffset?`, `DeferredUntil: DateTimeOffset?`, `PlannedDose: DoseDefinition?`, `Snapshot: DoseSnapshot?`, `SourceApp: String?`, `ExternalId: String?`, `Dose: Decimal?`, `DoseUnit: MedicationDoseUnit?`, `IsDoseEstimated: Boolean`, `IsDoseUnknown: Boolean`, `Route: RouteOfAdministration`, `Notes: String?` |
| `MedicationTemplate` | `ProfileId: Uuid`, `Name: String`, `Dose: DoseDefinition` |
| `MedicationPlan` | `ProfileId: Uuid`, `Name: String`, `StartsOn: Date`, `EndsOn: Date?`, `Doses: PlanDose[]` |
| `PlanDose` | `PlanId: Uuid`, `Dose: DoseDefinition`, `Recurrence: RecurrenceKind`, `AnchorAt: DateTimeOffset?`, `Interval: TimeSpan?`, `UtcTime: Time`, `IntervalDays: Int32`, `Weekdays: DayOfWeek[]`, `EffectiveFrom: Date?`, `EffectiveThrough: Date?` |
| `InventoryLot` | `ProfileId: Uuid`, `MedicationId: Uuid`, `BatchNumber: String?`, `ExpiresOn: Date?`, `OpenedOn: Date?`, `Unit: MedicationDoseUnit`, `LowStockThreshold: Decimal?`, `Entries: StockEntry[]` |
| `LabMarker` | `ProfileId: Uuid?`, `Code: String`, `DisplayName: String`, `DefaultUnit: LabUnit?`, `CustomUnit: String?`, `Category: LabMarkerCategory`, `IsBuiltIn: Boolean` |
| `LabReport` | `ProfileId: Uuid`, `CollectionDate: Date`, `CollectionTime: Time?`, `ReportDate: Date?`, `ReportTime: Time?`, `Specimen: String?`, `SourceKind: RecordSourceKind?`, `OtherSource: String?`, `Location: String?`, `AssayMethod: String?`, `SourceText: String?`, `SourceApp: String?`, `ExternalId: String?`, `Laboratory: String?`, `Notes: String?`, `Items: LabItem[]` |
| `LabItem` | `ReportId: Uuid`, `MarkerId: Uuid`, `Value: Decimal?`, `Unit: LabUnit?`, `SourceLine: String?`, `ReportedValue: String?`, `ReportedUnit: String?`, `ReferenceRangeText: String?`, `AssayMethod: String?`, `DetectionLimit: Decimal?`, `QuantificationLimit: Decimal?`, `CalibrationReview: CalibrationReview`, `ReviewedAt: DateTimeOffset?`, `ReviewNotes: String?`, `RefRangeLow: Decimal?`, `RefRangeHigh: Decimal?`, `IsAbnormal: Boolean?`, `Notes: String?` |
| `BodyMeasurementRecord` | `ProfileId: Uuid`, `Date: Date`, `Time: Time?`, `Height: Decimal?`, `HeightUnit: LengthUnit?`, `Weight: Decimal?`, `WeightUnit: MassUnit?`, `Bust: Decimal?`, `BustUnit: LengthUnit?`, `Underbust: Decimal?`, `UnderbustUnit: LengthUnit?`, `Waist: Decimal?`, `WaistUnit: LengthUnit?`, `Hips: Decimal?`, `HipsUnit: LengthUnit?`, `Notes: String?` |
| `GeneralMeasurementRecord` | `ProfileId: Uuid`, `Date: Date`, `Time: Time?`, `Type: GeneralMeasurementType`, `Value: Decimal`, `Unit: GeneralMeasurementUnit`, `Notes: String?` |
| `JournalRecord` | `ProfileId: Uuid`, `Date: Date`, `Time: Time?`, `Title: String?`, `MoodScore: Double?`, `Content: String?` |
| `Milestone` | `ProfileId: Uuid`, `Name: String` (not blank), `Date: Date` (past or future calendar date), `Notes: String?` |
| `MedicalEvent` | `ProfileId: Uuid`, `Type: MedicalEventType`, `Title: String`, `Date: Date`, `EndDate: Date?`, `Facility: String?`, `Notes: String?` |
| `SymptomDefinition` | `ProfileId: Uuid`, `Name: String`, `Description: String?` |
| `SymptomRecord` | `ProfileId: Uuid`, `SymptomDefinitionId: Uuid`, `JournalRecordId: Uuid?`, `StartedAt: DateTimeOffset`, `EndedAt: DateTimeOffset?`, `Severity: Int32?`, `Notes: String?` |
| `Attachment` | `LabReportId: Uuid?`, `MedicationId: Uuid?`, `MedicalEventId: Uuid?`, `JournalRecordId: Uuid?`, `FileName: String`, `ContentType: String`, `Content: Bytes` |
| `EstimationPreference` | `ProfileId: Uuid`, `TargetId: String`, `AlgorithmId: String`, `ParameterSetId: String`, `PersonalPkModelId: Uuid?`, `MarkerId: Uuid?`, `CalibrationMethodId: String`, `Settings: EstimationSetting[]` |
| `PersonalPkModel` | `ProfileId: Uuid`, `TargetId: String`, `AlgorithmId: String`, `ParameterSetId: String`, `SeriesId: Uuid`, `ModelName: String`, `ModelVersion: String`, `Revision: Int32`, `MarkerId: Uuid?`, `FitMethod: String?`, `FittedAt: DateTimeOffset?`, `Notes: String?`, `RouteAdjustments: PkRouteAdjustment[]`, `Parameters: PkParameter[]`, `Observations: PkObservation[]` |
| `PkRouteAdjustment` | `ModelId: Uuid`, `CompoundCode: String`, `Route: RouteOfAdministration`, `MedicationId: Uuid?`, `Source: String`, `Settings: EstimationSetting[]` |
| `PkParameter` | `ModelId: Uuid`, `Name: String`, `Unit: String?`, `Shape: ParameterShape`, `Rows: Int32`, `Columns: Int32`, `Values: PkParameterValue[]` |
| `PkObservation` | `ModelId: Uuid`, `LabItemId: Uuid`, `CollectedAt: DateTimeOffset`, `Observed: Decimal`, `Predicted: Decimal`, `Unit: String`, `Residual: Decimal` |

| Nested value | Members |
| --- | --- |
| `PreparationForm` | `Value: String` |
| `VehicleType` | `Value: String` |
| `BodyRegion` | `Value: String` |
| `AdministrationSite` | `Region: BodyRegion`, `Side: Laterality?`, `Description: String?` |
| `TopicalProduct` | `Value: String` |
| `GelDetails` | `AreaCm2: Decimal?`, `WashAfterHours: Decimal?`, `CoApplied: TopicalProduct?`, `ProductName: String?` |
| `SublingualDetails` | `DurationMinutes: Decimal` |
| `PatchDetails` | `ReleaseMcgPerDay: Decimal?`, `PlannedWearHours: Decimal?` |
| `AdministrationDetails` | `Site: AdministrationSite?`, `Gel: GelDetails?`, `Sublingual: SublingualDetails?`, `Patch: PatchDetails?` |
| `DoseEstimationInput` | `AlgorithmId: String`, `Name: String`, `Value: Decimal`, `Unit: String?` |
| `IngredientAmount` | `Name: String`, `Code: String?`, `MassMg: Decimal` |
| `DeviceContent` | `Name: String`, `Code: String?`, `LoadedMassMg: Decimal?` |
| `DoseDefinition` | `MedicationId: Uuid?`, `Formulation: CompoundInfo?`, `DirectIngredients: IngredientAmount[]`, `Device: DeviceContent?`, `Quantity: Decimal?`, `Unit: MedicationDoseUnit?`, `Route: RouteOfAdministration`, `Administration: AdministrationDetails` |
| `PkParameterValue` | `Row: Int32`, `Column: Int32`, `Value: Decimal`, `At: DateTimeOffset?` |
| `EstimationSetting` | `Name: String`, `DecimalValue: Decimal?`, `BooleanValue: Boolean?`, `TextValue: String?`, `Unit: String?` |
| `CompoundInfo` | `Form: PreparationForm?`, `FormName: String?`, `Vehicle: VehicleType?`, `VehicleOrBase: String?`, `Notes: String?`, `GramsPerPump: Decimal?`, `MlPerPump: Decimal?`, `GramsPerSachet: Decimal?`, `ContainerVolumeMl: Decimal?`, `ContainerWeightGrams: Decimal?`, `Ingredients: ActiveIngredient[]` |
| `ActiveIngredient` | `SubstanceName: String`, `SubstanceCode: String?`, `Strength: Decimal`, `PerUnit: MedicationDoseUnit`, `IsPercent: Boolean` |
| `DoseSnapshot` | `MedicationId: Uuid?`, `GenericName: String`, `BrandName: String?`, `SubstanceCode: String?`, `ProductCode: String?`, `DosageForm: String?`, `IsCompounded: Boolean`, `Formulation: CompoundInfo?`, `PatchReleaseMcgPerDay: Decimal?`, `Quantity: Decimal?`, `Unit: MedicationDoseUnit?`, `Ingredients: IngredientDose[]` |
| `IngredientDose` | `Name: String`, `Code: String?`, `CompoundMassMg: Decimal?`, `Conversion: HormoneMass?`, `ActiveEquivalentMg: Decimal?` |
| `HormoneMass` | `ParentCode: String`, `MolecularWeight: Decimal`, `ParentMolecularWeight: Decimal` |
| `StockEntry` | `Id: Uuid`, `RecordedAt: DateTimeOffset`, `Action: StockAction`, `Quantity: Decimal`, `Notes: String?` |

### Relationships and preservation

- Profile height and weight are independent of dated body measurement records. Each profile value must be positive and supplied together with its corresponding unit, or both must be absent. Adding, editing or removing a measurement does not implicitly change a profile value.
- A `BodyMeasurementRecord` requires at least one measurement. Each value (height, weight, bust, underbust, waist or hips) must be positive and paired with its own unit. Omit both fields for an unrecorded measurement. Length units may differ within a record.

- Each tracked record appears once, with IDs unique within its record type across the snapshot. A `StockEntry.Id` is unique within its lot. References resolve by ID and target type inside the same snapshot, including references to archived records; their declaration order is irrelevant.
- A present `ProfileId` must be non-zero and refer to a `Profile`. References between profile-owned records must stay within that profile. Built-in lab markers (`IsBuiltIn: true`) have no `ProfileId` and are shared; custom markers require a `ProfileId` and may be referenced only within that profile.
- `MedicationPlan.Doses`, `LabReport.Items`, and `PersonalPkModel.Parameters`, `RouteAdjustments` and `Observations` are the only locations for those child records. Children inherit the owning profile; do not write a separate `ProfileId` for them. Preserve their respective `PlanId`, `ReportId`, and `ModelId`; each must match its containing record's `Id`.
- `MedicationId` refers to a `Medication`; `MarkerId` refers to a `LabMarker`; `SymptomDefinitionId` and `JournalRecordId` refer to a `SymptomDefinition` and `JournalRecord`; `LabItemId` refers to a nested `LabItem`. The lab item must belong to the fit's profile. The referenced result must retain the model marker. Preserve the observed and predicted values at fit time across later corrections.
- Preserve `LabReport.Location`, report-level `AssayMethod`, item-level `AssayMethod` and optional source information independently. `OtherSource` is required and nonblank when `SourceKind` is `Other` and absent otherwise. `SourceText` and `LabItem.SourceLine` contain optional original text. They may contain personally identifying information. No text extraction is required.
- An attachment has exactly one non-null parent reference, to the indicated lab report, medication, medical event, or journal record. It inherits that parent's profile. Its `Content` is the non-empty original byte sequence; preserve `FileName` and `ContentType`. A filename is metadata, not a path. Do not fetch or execute referenced content.
- Export original lab result and unit text alongside any numeric readings. A censored or qualitative value is not necessarily a number. `ProductCode` is optional catalog metadata, not a reference to a catalog entry; `BatchNumber` is optional inventory lot metadata, not a substitute for a lot ID.
- Every `PkObservation` must include `Residual`, including when it is zero. Writers compute it as `Observed - Predicted` in the same unit using the values recorded at fit time. Readers require a valid `Decimal` in the selected format and recompute the residual from those two values. A different numeric value on the wire does not override the computed result.
- The static medication catalog, generated `ScheduledDose` values, `InventoryLot.Remaining`, and `InventoryLot.IsLow` are not exported. Built-in `LabMarker` records are exported as data, not regenerated from the library on read.

### Estimation preferences and personal models

- At most one active preference per profile and target. Archived preferences may coexist. A preference pins a specific model record by ID. Profile, target, algorithm and parameter set must match. An active preference requires an active selected revision.
- A series ID identifies one profile and target globally. Each revision is positive and unique within its series. Give each revision and its children new record IDs. A copy to another profile requires a new series ID.
- A model can exist without a medication, marker or fit. Supply fit time and nonblank method together. Observations also require a marker matching each referenced result in the same profile. A new fit requires eligible numeric results. Preserve historical observations across lab corrections, exclusions and archival. Keep referenced marker identities intact. Fitted revisions are immutable except for archival and notes. Delete fitted history only when clearing the entire profile.
- TargetId, AlgorithmId, ParameterSetId and CalibrationMethodId are nonblank, case-sensitive strings. Preserve unrecognized IDs and external fits. A reader does not need the algorithm to exchange its configuration. Execution requires a registered algorithm and supported configuration.
- Each Settings collection is an unordered set keyed by the case-sensitive Name. Names are nonblank without surrounding whitespace. Supply exactly one of DecimalValue, BooleanValue and TextValue. Zero, false and empty text count as values. An optional Unit must be nonblank. Each value is a scalar. Never serialize an object or array into TextValue. The algorithm defines keys, types, units, ranges and defaults.
- Each active adjustment is unique by model, canonical compound code, route and optional medication ID. Trim and uppercase codes, mapping EEN to EN and BICAL to BICA. A matching medication-specific adjustment replaces the general adjustment for the same compound and route. Direct doses use general adjustments.
- Each `PkParameter.Name` is unique within its model, nonblank and free of surrounding whitespace. A supplied `Unit` must be nonblank. `Rows` and `Columns` are positive. A `Scalar` has one row and one column, a `Vector` has one column, and a `Matrix` permits any positive dimensions.
- `Values` is nonempty. Either omit `At` on every cell for one timeless frame or supply it on every cell for a time series. Group cells by UTC instant. In each frame, supply exactly one decimal value at each zero-based `(Row, Column)` coordinate within the declared dimensions. Preserve coordinates even when values repeat or equal zero.
- Parameters and observations document a fit. The built-in concentration estimator applies active route adjustments and recalibrates according to the preference. It does not interpret historical parameters as overrides.

#### Built-in calibration 2.0.0

This is an execution vocabulary for the existing `EstimationPreference` record. Both protocol versions remain unchanged. Preserve unfamiliar method IDs, setting names and scalar values during exchange. A client lacking the requested method or settings must decline execution instead of substituting defaults. Do not expand omitted settings on import. Dots in names are literal characters. The same scalar rules apply in all four formats.

For E2 or total testosterone calibration supply the matching total-hormone `MarkerId` and a nonnegative `Baseline`. Keep the PK model in `AlgorithmId` and the population priors in `ParameterSetId`. Specify `CalibrationMethodId` explicitly, including `None` for disabled calibration. CPA and BICA runs require `None`, no marker and absent or zero baseline.

| CalibrationMethodId | Supported choices |
| --- | --- |
| `None` | No fit. Use default Parameters and Routes. |
| `Amplitude`, `AmplitudeAndAbsorption` | Shared profile fits with parameters selected by the ID. Omit Parameters or leave it at its default. |
| `Profile` | Shared routes with Amplitude or AmplitudeAbsorption |
| `Mipd`, `Ekf`, `FullBayes`, `Mcmc` | All parameter and route choices |
| `HybridMipd` | Requires an amplitude component |
| `OuKalman` | Amplitude only |

Use `TextValue` without a unit for these case-sensitive choices. The first value in each row is the default.

| Name | Values |
| --- | --- |
| `Parameters` | `Amplitude`, `AmplitudeClearance`, `AmplitudeAbsorption`, `All`, `Clearance`, `Absorption`, `ClearanceAbsorption` |
| `History` | `Retrospective`, `Forward` |
| `Routes` | `Shared`, `Isolated`, `Independent` |
| `Fallback` | `Amplitude`, `Population`, `Reject` |

Forward refits use only eligible results available by each instant, including issue, creation, update and review times. Retrospective uses the final fit. Independent jointly estimates route effects. Isolated requires a dominant modeled route. Absorption applies to injection depots. Fallback controls insufficient evidence or failed posterior diagnostics. See [estimator behavior](../Documents/Calibration.md).

Use `DecimalValue` for all numbers, including integers. Omit `Unit` or supply the exact unit shown. Unmarked numeric controls accept omitted units or `1`. Bounds are inclusive unless stated otherwise.

| Name | Default | Constraint |
| --- | --- | --- |
| `Baseline` | absent | ≥ 0, E2 `pg/mL`, T `ng/dL`, CPA and BICA `ng/mL` |
| `Shbg`, `Albumin` | absent | T only, ≥ 0, respectively `nmol/L` and `g/dL` |
| `MaximumAmplitudeFold` | 20 | 1.01–100 |
| `MaximumAbsorptionFold`, `MaximumClearanceFold` | 4 | 1.01–20 |
| `LogResidualScale` | 0.30 | 0.01–2 |
| `MinimumDrugContribution` | E2 1, T 5 | > 0, same unit as Baseline |
| `SampleClusterHours` | 6 | Positive duration in `h` fitting at least one 100 ns tick and at most Int64.MaxValue ticks |
| `MinimumAbsorptionClusters` | 3 | Integer 3–2147483647 |
| `MinimumClusters` | 3 | Integer 2–100 |
| `IsolationFraction` | 0.95 | 0.51–1 |
| `PriorLogSd` | 0.5 | 0.001–5 |
| `CredibleMass` | 0.95 | 0.5–0.999 |
| `Mipd.Iterations`, `HybridMipd.Iterations` | 32 | Integer 1–200 |
| `HybridMipd.MemoryDays`, `OuKalman.MemoryDays` | 60 | 0.01–10000 |
| `Ekf.ProcessSdPerDay` | 0.02 | 0–1 |
| `FullBayes.Draws`, `Mcmc.Draws` | 2048, 2000 respectively | Integer 64–100000 |
| `FullBayes.Seed`, `Mcmc.Seed` | 42 | Integer 0–2147483647 |
| `FullBayes.DriftSdPerYear` | 0.1 | 0–2 |
| `Mcmc.Warmup` | 500 | Integer 0–50000 |
| `Mcmc.ProposalSd` | 0.12 | 0.001–2 |
| `Mcmc.MaxEvaluations` | 100000 | Integer 128–500000 |

Mcmc requires a budget of at least `2 × runs × (1 + Warmup + Draws)` for two chains. Count one retrospective run or one per distinct eligible result availability instant in Forward mode. A seed alone does not guarantee identical draws across runtimes.

Store optional paired post-processing on the Estradiol preference. `CpaInteraction.ApplyEstradiolAmplitudeToCpa` and `CpaInteraction.ApplyCpaInhibitionToEstradiol` use `BooleanValue`, default false, without units. Transfer requires Shared routes. `CpaInteraction.MaximumInhibition` defaults to 0.20 in [0, 1), `CpaInteraction.HalfMaxNgPerMl` to 50 in `ng/mL` (> 0), and `CpaInteraction.HillExponent` to 1 in (0, 10]. These three use DecimalValue. Apply only when evaluating a matched E2 and CPA pair for the same profile and cutoff. Single-target estimates remain unchanged.

Example JSON fragment for an E2 preference with a matching marker, showing only the calibration fields.

```json
{
  "CalibrationMethodId": "Mcmc",
  "Settings": [
    { "Name": "Baseline", "DecimalValue": 12.5, "Unit": "pg/mL" },
    { "Name": "Parameters", "TextValue": "AmplitudeClearance" },
    { "Name": "History", "TextValue": "Forward" },
    { "Name": "Routes", "TextValue": "Independent" },
    { "Name": "Fallback", "TextValue": "Population" },
    { "Name": "Mcmc.Seed", "DecimalValue": 0 },
    { "Name": "Mcmc.ProposalSd", "DecimalValue": 0.125 },
    { "Name": "CpaInteraction.ApplyCpaInhibitionToEstradiol", "BooleanValue": false },
    { "Name": "CpaInteraction.HalfMaxNgPerMl", "DecimalValue": 50, "Unit": "ng/mL" }
  ]
}
```

### Open identifiers and administration details

`BodyRegion`, `PreparationForm`, `VehicleType` and `TopicalProduct` are separate open identifier types. Each is a mapping with one required case-sensitive, nonblank `Value` string without surrounding whitespace. Preserve unfamiliar values exactly. For example, an application site may be encoded as `{"Region":{"Value":"UpperArm"},"Side":"Left"}`. Display names and descriptions are independent of identifier values.

| Type | Built-in values |
| --- | --- |
| `BodyRegion` | `Arm`, `UpperArm`, `Forearm`, `Shoulder`, `Abdomen`, `Thigh`, `Buttock`, `Hip`, `Chest`, `Back`, `Scrotum` |
| `PreparationForm` | `Solution`, `Suspension`, `Emulsion`, `Gel`, `Cream`, `Tablet`, `Capsule`, `Patch`, `Implant`, `PowderForSuspension` |
| `VehicleType` | `Oil`, `Aqueous`, `Hydroalcoholic` |
| `TopicalProduct` | `None`, `Sunscreen`, `Moisturizer` |

- `Administration` is required on both definitions and logs. Use `{}` when no details are known. Omitted information stays unknown. A supplied site description must be nonblank.
- Only `TransdermalGel` permits `Gel`. Include at least one of positive `AreaCm2`, nonnegative `WashAfterHours` or `CoApplied`. A nonblank `ProductName` requires `CoApplied`. Explicit `None` records known absence of a co-applied product.
- For `TransdermalGel`, store the known application region in `Administration.Site.Region` even when `Administration.Gel` is absent. With `ParameterSetId` set to `Oyama`, the E2 model applies a 5× exposure multiplier for `Scrotum` (0.25 versus 0.05 for `Arm`, `UpperArm` or `Thigh`). Preserve the recorded dose and apply the site multiplier once during estimation.
- Only `Sublingual` permits `Sublingual` details. If supplied, `DurationMinutes` must be positive. Quick, Casual, Standard and Strict are presets for 2, 5, 10 and 15 minutes. Encode only the decimal duration and preserve fractional minutes without rounding to a preset. Built-in model 1.4.0 interpolates tiered fast fractions linearly between these times and clamps to the endpoint fractions outside the range. A single-dose `FastFraction` overrides a route override, which takes precedence over the duration rule. Preserve historical records even when duration or gel site is unknown.
- Only `TransdermalPatch` permits `Patch`. The object is optional. When present, supply at least one of `ReleaseMcgPerDay` and `PlannedWearHours`. Each supplied value must be positive.
- `UnspecifiedInjection` records a known injection with unknown anatomical route. Preserve it separately from `IntramuscularInjection` and `SubcutaneousInjection`. The derived injection category has no wire member. A common route in a catalog does not establish an actual route or estimator support.
- In a formulation, a nonblank `FormName` requires `Form`. Preserve `VehicleOrBase` independently of `Vehicle`. Package quantities and ingredient strengths must be positive. Each ingredient requires a nonblank name and a preparation unit other than `Mg` or `Mcg`. Percent strength uses a `Gram` or `Ml` basis and converts to mg per unit by multiplying by ten. Combined per-gram strength must not exceed 1,000 mg/g.

### Dose definitions, templates and plans

A `DoseDefinition` has exactly one source. Always write `DirectIngredients`, using an empty array for the other three sources. Use the actual preparation unit when converting quantities. Package size alone does not establish an administered quantity.

| Source | Requirements |
| --- | --- |
| `MedicationId` | Reference a product in the same profile. Supply positive `Quantity` and its `Unit`. |
| `DirectIngredients` | Supply one or more named ingredients with positive `MassMg`. Omit `Quantity` and `Unit`. |
| `Formulation` | Supply a nonempty formulation and a positive quantity in a compatible preparation unit. Every ingredient must have a computable mass. |
| `Device` | Supply a nonblank name for one patch or implant. A known `LoadedMassMg` must be positive. Preserve an unknown mass as absent. |

For `TransdermalPatch` and `Implant`, use either a product ID or device content. Quantity must be one and the unit must be `Patch` or `Implant` respectively. Other routes prohibit these units and device content. Loaded mass and daily release rate are independent.

A `MedicationTemplate` stores a named reusable definition in one profile. Copying a template into a plan creates an independent definition. Template and plan names must be nonblank. Plan dates and dose effective dates are inclusive. An end cannot precede its corresponding start. Archived plans and archived plan doses generate no occurrences.

- `Calendar` uses `UtcTime` and positive `IntervalDays`. Count whole UTC days from `EffectiveFrom` or, if absent, `StartsOn`. Apply the weekday filter after the interval test. Weekdays are unique and an empty array permits every day. Omit `AnchorAt` and `Interval`.
- `FixedInterval` requires `AnchorAt` and an `Interval` of at least one minute. Generate instants at the anchor plus nonnegative integer multiples of the interval, limited to the plan and effective windows. A UTC day may have multiple occurrences. Write `UtcTime` as `"00:00:00.0000000"`, `IntervalDays` as `1` and `Weekdays` as `[]`.

### Medication logs and snapshots

- Supply `PlanDoseId`, `ScheduledAt` and `PlannedDose` together or omit all three. The plan dose must belong to the same profile. Its medication ID, the planned definition's ID and the log's medication ID must agree, including absence. Each plan dose and scheduled instant pair is unique. Keep the original definition after a plan edit. For a saved product, the planned definition retains its ID and the actual snapshot freezes the formulation. Never infer actual use from a schedule.
- Only `Deferred` requires and permits `DeferredUntil`. It must follow `ScheduledAt` when the latter exists. Non-completed logs use event type `Administration`, empty administration details and no actual quantity, unit, snapshot, start event, lot or estimation inputs. Both dose flags are false. A non-completed direct log requires a plan link.
- Completed `Administration`, `PatchApplied` and `ImplantInserted` events require a snapshot and no start event. Only these events may reference an inventory lot, which must match the product and profile. Lot usage does not change stock automatically. Direct entries have no lot.
- Ordinary administrations exclude patch and implant routes and units. A known product dose has a positive quantity and unit. An unknown product dose uses `IsDoseUnknown`, omits quantity and unit, and cannot be estimated. Direct ingredient entries omit quantity, unit and formulation and retain positive ingredient masses. Direct formulation entries preserve the quantity, unit, formulation and calculated ingredient masses.
- A device start records one matching device. Without a saved product, preserve one named ingredient and omit its mass when unknown. A completed removal references exactly one corresponding start via `StartEventId`. Match profile, route and medication ID, including absence. A start has at most one removal. Reject earlier removals when the dates or known times establish ordering. Omit snapshot, plan link, dose, unit and lot on removal. Use empty details and inputs and set both dose flags to false.
- Snapshot medication ID, quantity and unit match the actual log, including absent values. Preserve product metadata, formulation, ingredient order and conversion factors independently of the current catalog. For known mass and conversion, `ActiveEquivalentMg` equals `CompoundMassMg × ParentMolecularWeight / MolecularWeight`. Both molecular weights are positive. Omit the equivalent if either input is unknown. Storage keys, ingredient positions and navigation properties are outside the wire schema.
- Optional `BodyWeightKg` is positive. Preserve it independently of measurements. The built-in estimator selects the latest eligible weight at each evaluation instant, preferring a measurement over a log at equal times. It excludes date-only measurements and estimated dose times, rejects conflicting same-source values and uses the request weight before the first observation. Preserve the actual weight. For Kira estradiol only, model 1.4.0 uses an effective weight for distribution volume during prediction and calibration. Use 45 kg through 45 kg, the selected weight from 48 kg onward and `45 + 3(2u² − u³)` between them, where `u = (kg − 45)/3`.
- `EstimationInputs` is an array unique by case-sensitive `(AlgorithmId, Name)`. Both strings are nonblank without surrounding whitespace. Supply a decimal value and an optional nonblank unit. Preserve other algorithms' inputs without applying them. For supported overrides, a matching single-dose input takes precedence over personal adjustments and then the default derived from recorded facts. Unknown optional modifiers leave the base calculation unchanged with a diagnostic. A missing required input or known incompatible preparation may prevent estimation.

### Nasal and implant estimation

Built-in model 1.6.0 adds nasal and implant estimation for E2 and testosterone to the `HRTDB` and `Kira` parameter sets. Other sets do not inherit these routes. This requires no new wire fields or schema version.

- Record a nasal dose as `Administration` with route `Intranasal`. The estimator applies first-order absorption to the positive, non-estimated `ActiveEquivalentMg` from the dose snapshot.
- Record insertion as `ImplantInserted` with route and unit `Implant`. Quantity is one device, not its mass. A positive, non-estimated `ActiveEquivalentMg` is required for estimation; unknown loads remain valid historical records.
- Use a default full release duration of 4,320 hours for E2 or `24 / 0.0065` hours for testosterone. Override it with a positive `EstimationInputs` value named `ImplantReleaseHours` for the selected `AlgorithmId`. Omit `Unit` or use `h`. Do not interpret the override as an observed removal.
- Divide the active-equivalent load by the full release duration to determine the constant input rate. A valid linked `ImplantRemoved` with a known time, available at `AsOf`, can shorten delivery without changing that rate. Conflicting or invalid linked removals leave a gap. After delivery stops, only elimination continues.

### Patch estimation

Preserve the single-device load, the snapshot release rate, the application release rate and the planned duration independently. Omit unknown values. Never infer a daily rate from the load or write an estimated end as a removal. A brand is optional. A missing estimator input does not invalidate a historical record.

Built-in model 1.7.0 uses the following rules for supported patch ingredients. Other algorithms may interpret the same recorded facts independently.

- Prefer `Administration.Patch.ReleaseMcgPerDay` over `Snapshot.PatchReleaseMcgPerDay`. Divide µg/day by 24,000 to obtain mg/hour for constant input. If neither rate is present, a known, positive, non-estimated `ActiveEquivalentMg` enables first-order absorption from the load (`PatchLoadUsed`). The parameter set supplies the absorption coefficient. Do not add the two modes together.
- A valid linked removal available at `AsOf` ends delivery. With no removal, use `PlannedWearHours` when available (`PlannedWearUsed`). Conflicting or invalid linked removals leave a gap. After delivery stops, only elimination continues.
- With neither removal nor planned duration, assume ongoing wear, including after `AsOf` (`PatchWearOpen`). Leave the reported wear duration absent. A caller can opt into `LimitOpenPatchWearToCutoff`; estimates after `AsOf` then include only previously delivered exposure, mark history incomplete and omit the total. This option, diagnostics and calculated values are runtime-only, not wire fields.

### Enumerations

| Type | Accepted tokens |
| --- | --- |
| `BiologicalSex` | `Male`, `Female`, `Intersex` |
| `CalibrationReview` | `Unreviewed`, `Reviewed`, `Excluded` |
| `DayOfWeek` | `Sunday`, `Monday`, `Tuesday`, `Wednesday`, `Thursday`, `Friday`, `Saturday` |
| `GeneralMeasurementType` | `BloodPressureSystolic`, `BloodPressureDiastolic`, `HeartRate`, `BloodOxygen`, `BloodGlucose`, `BodyTemperature`, `BodyFatPercentage`, `Other` |
| `GeneralMeasurementUnit` | `Mmhg`, `KPa`, `BeatsPerMinute`, `Celsius`, `Fahrenheit`, `Percentage`, `MmolPerL`, `MgPerDl` |
| `HrtType` | `Feminizing`, `Masculinizing` |
| `LabMarkerCategory` | `SexHormones`, `Gonadotropins`, `PituitaryHormones`, `Thyroid`, `BloodCount`, `LiverFunction`, `KidneyFunction`, `Lipids`, `GlucoseMetabolism`, `Other` |
| `LabUnit` | `UgPerMl`, `UgPerDl`, `UgPerL`, `NgPerMl`, `NgPerDl`, `NgPerL`, `PgPerMl`, `PgPerDl`, `PgPerL`, `NmolPerMl`, `NmolPerDl`, `NmolPerL`, `PmolPerDl`, `PmolPerL`, `MmolPerL`, `IuPerMl`, `MiuPerMl`, `MicroIuPerMl`, `IuPerL`, `MiuPerL`, `MEqPerL`, `GPerL`, `GPerDl`, `MgPerDl`, `NumberPerMicroL`, `Percentage`, `UPerL` |
| `LengthUnit` | `Centimeter`, `Inch` |
| `MassUnit` | `Kilogram`, `Pound` |
| `MedicalEventType` | `Other`, `Surgery`, `Gonadectomy`, `TherapyStarted`, `TherapyPaused`, `TherapyResumed`, `RegimenChanged`, `TherapyStopped` |
| `MedicationCategory` | `Estrogen`, `Progestogen`, `Antiandrogen`, `FiveAlphaReductaseInhibitor`, `Serm`, `GnrhAgonist`, `GnrhAntagonist`, `UnspecifiedGnrhTherapy`, `Androgen`, `Other` |
| `MedicationDoseUnit` | `Mg`, `Mcg`, `Ml`, `Gram`, `Drops`, `Pumps`, `Sachet`, `Tablet`, `Capsule`, `Spray`, `Patch`, `Implant`, `InternationalUnit`, `Vial`, `Syringe` |
| `MedicationEventType` | `Administration`, `PatchApplied`, `PatchRemoved`, `ImplantInserted`, `ImplantRemoved` |
| `MedicationStatus` | `Completed`, `Missed`, `Skipped`, `Deferred`, `Cancelled` |
| `Laterality` | `Left`, `Right`, `Bilateral`, `Midline` |
| `RecurrenceKind` | `Calendar`, `FixedInterval` |
| `RecordSourceKind` | `Manual`, `DocumentExtraction`, `Device`, `ExternalApplication`, `Import`, `Other` |
| `ParameterShape` | `Scalar`, `Vector`, `Matrix` |
| `RouteOfAdministration` | `Oral`, `Sublingual`, `Buccal`, `TransdermalPatch`, `TransdermalGel`, `IntramuscularInjection`, `SubcutaneousInjection`, `Vaginal`, `Rectal`, `Intranasal`, `Implant`, `UnspecifiedInjection` |
| `StockAction` | `Receipt`, `Use`, `Loss`, `Recount` |
| `VersionType` | `Unknown`, `Release`, `Stable`, `Preview`, `Beta`, `Alpha`, `Canary`, `Nightly`, `Dev`, `Debug`, `Local` |

### Example: empty snapshot

JSON:

```json
{
  "GeneralVersion": {"Major": 0, "Minor": 0, "Patch": 0, "Revision": 0, "Type": "Unknown", "Tag": null, "Hash": null, "Build": null, "Comment": null},
  "Profiles": [], "Medications": [], "MedicationLogs": [], "MedicationTemplates": [], "MedicationPlans": [],
  "InventoryLots": [], "LabMarkers": [], "LabReports": [], "BodyMeasurementRecords": [],
  "GeneralMeasurementRecords": [], "JournalRecords": [], "Milestones": [], "MedicalEvents": [],
  "SymptomDefinitions": [], "SymptomRecords": [], "Attachments": [], "EstimationPreferences": [], "PersonalPkModels": []
}
```

YAML:

```yaml
GeneralVersion: {Major: 0, Minor: 0, Patch: 0, Revision: 0, Type: "Unknown", Tag: null, Hash: null, Build: null, Comment: null}
Profiles: []
Medications: []
MedicationLogs: []
MedicationTemplates: []
MedicationPlans: []
InventoryLots: []
LabMarkers: []
LabReports: []
BodyMeasurementRecords: []
GeneralMeasurementRecords: []
JournalRecords: []
Milestones: []
MedicalEvents: []
SymptomDefinitions: []
SymptomRecords: []
Attachments: []
EstimationPreferences: []
PersonalPkModels: []
```

## Encrypted envelope

Serialize the entire snapshot first, then encrypt its exact bytes in the selected format. The outer envelope uses the same format as the plaintext snapshot. It contains exactly the members below. The snapshot version and all Domain data, including attachment metadata and content, remain inside the ciphertext. The envelope does not hide the approximate size of the snapshot.

| Root member | Type and meaning |
| --- | --- |
| `EnvelopeVersion` | Mapping with exactly four required non-negative `Int32` members, `Major`, `Minor`, `Patch`, and `Revision`. See [Supported versions](#supported-versions) for the required envelope version. |
| `KeyDerivation` | String, either `Argon2id` for a password or `HkdfSha512` for an external high-entropy key. |
| `Salt` | `Bytes`; exactly 16 decoded bytes, generated independently for each export by a cryptographically secure random generator. JSON/YAML use canonical Base64; BSON uses binary subtype `0x00`; MessagePack uses `bin`. |
| `Ciphertext` | `Bytes`; authenticated encrypted snapshot with the byte layout below. JSON/YAML use canonical Base64; BSON uses binary subtype `0x00`; MessagePack uses `bin`. |

### Key derivation

Derive exactly 64 bytes using the selected method. The first 32 bytes are the outer AES key and the last 32 bytes are the inner Twofish key. Do not serialize the password, external key, or derived key.

- `Argon2id`: use Argon2id as specified by RFC 9106 (algorithm revision 1.3, identifier `0x13`), with 65,536 KiB memory, 3 iterations, 4 lanes, and the decoded `Salt`. The password is the UTF-8 encoding of the supplied Unicode string, with no BOM, trimming, normalization, or terminator. Do not supply an Argon2 secret or associated data.
- `HkdfSha512`: use HKDF Extract and Expand (RFC 5869) with HMAC-SHA-512, the decoded `Salt`, and the ASCII bytes of `HRTDB DATA Encryption` as `info` (no terminator). Input key material must be an externally supplied cryptographically random key of at least 32 bytes, not a password or human-chosen phrase.

The file cannot override key derivation parameters. Reject an unsupported method and invalid salt length before deriving a key.

### Authentication and byte layout

`||` denotes byte concatenation. Build the same associated data (`Aad`) for both encryption layers:

```text
Aad = ASCII("HRTDB DATA\n") || ASCII(Format) || ASCII("\n")
      || ASCII(EnvelopeVersion) || ASCII("\n")
      || ASCII(KeyDerivation) || ASCII("\n") || SaltBytes
```

Encode `EnvelopeVersion` as four unsigned decimal components in the listed order, separated by dots without leading zeros. `HRTDB DATA` is the associated-data prefix, not a file signature in this layout. `Format` is the exact ASCII token `Json`, `Yaml`, `Bson`, or `MessagePack`, corresponding to the selected file format. `KeyDerivation` is the exact field value, `\n` is one LF byte, and `SaltBytes` is the decoded salt, not its Base64 text or binary framing. There is no trailing delimiter after `SaltBytes`. This binds the outer format, envelope version, key derivation method, and salt without depending on mapping order or serialized header whitespace.

1. Generate independent random nonces for each encryption: 16 bytes for Twofish-EAX and 12 bytes for AES-GCM. Use 16-byte authentication tags for both layers.
2. Encrypt the snapshot with Twofish-256-EAX (inner key, EAX nonce, `Aad`). The inner result is `EaxCiphertext || EaxTag`.
3. Encrypt `EaxNonce || EaxCiphertext || EaxTag` with AES-256-GCM (outer key, GCM nonce, `Aad`). The outer result is `GcmCiphertext || GcmTag`.
4. Store `GcmNonce || GcmCiphertext || GcmTag` in `Ciphertext`. JSON/YAML use its canonical Base64 encoding; BSON uses binary subtype `0x00`; MessagePack uses `bin`. There are 60 bytes of overhead before Base64 encoding. The EAX nonce and tag are inside the outer ciphertext; they are not separate envelope fields.

Reject missing or unsupported envelope versions before key derivation. Re-export older unversioned encrypted files with the new writer after reading them with the previous reader. To read, validate the envelope and decode its binary members according to the selected format. Reject any ciphertext shorter than the fixed overhead. Derive the key, reconstruct `Aad`, authenticate and decrypt the GCM layer, then authenticate and decrypt the EAX layer. Release and parse the snapshot only after both authentications succeed. Reject the whole file on failure; do not fall back to plaintext or a different credential mode. After successful authentication, validate the decoded snapshot and check `GeneralVersion` before accepting any record.

Twofish-EAX and AES-GCM operations must use established cryptographic libraries and the exact parameters above. The HRTDB `LayeredEncryption` primitive implements this byte layout and accepts `Aad` as application input. The library's XTS data-unit primitive is not an export format. For double-layer XTS storage encryption (Twofish-256-XTS followed by AES-256-XTS), we recommend using HMAC-SHA-512 to verify data integrity.

## Conformance checks

- JSON, YAML, BSON, and MessagePack for the same dataset decode to the same values, including decimal quantities, archived and nested records, historical dose snapshots, ordered stock entries, and exact attachment bytes.
- Check a multi-profile snapshot with shared and custom lab markers, both forms of direct administration, a linked inventory lot without a batch number, and a UTC recurrence. Reject cross-profile references, a lot for a different medication, and a direct log missing its snapshot. Verify that an offset-bearing timestamp normalizes to the same instant and that a date-only record stays date-only.
- For an observation with `Observed = 37` and `Predicted = 36`, verify that writers emit `Residual = 1`. Reject a missing, null, or incorrectly typed residual. If the input contains a valid decimal value of 2 instead, the reconstructed residual is still 1.
- Missing required members, duplicate keys or IDs, dangling typed references, unknown members or enum tokens, and unsupported version tuples are rejected without substituting defaults.
- Test both credential modes in every format. An encrypted snapshot must round-trip. Incorrect credentials, changed salt, changed or truncated ciphertext, and a changed format must fail authentication or envelope validation without releasing any plaintext.
- Do not log exported records, attachment contents, credentials, keys, or decrypted bytes. Bound input and allocation sizes before processing untrusted files; an implementation that cannot handle a file must reject it rather than silently truncate the export. The .NET MessagePack implementation limits each document to 128 MiB, 32 levels (root at level 1), and 1,000,000 value nodes including containers but excluding map keys.

## Repository references

- [Domain models](../HRTDB.Domain/Models/), [enumerations](../HRTDB.Domain/Enums/), and [serialization settings](../HRTDB.Domain/HrtDbSerializationSettings.cs) describe the source model and its existing serialization behavior. The wire rules in this document are stricter than the generic serializer defaults.
- [Persistence mappings](../HRTDB.Entities/Configurations/) describe how tracked records are stored; the protocol is not a copy of the SQL tables.
- [Layered encryption](../HRTDB.Cryptography/Algorithms/LayeredEncryption.cs), [password derivation](../HRTDB.Cryptography/Algorithms/PasswordKeyDerivation.cs), and [entropy derivation](../HRTDB.Cryptography/Algorithms/EntropyKeyDerivation.cs) are the corresponding HRTDB primitives, not required dependencies for interoperable implementations.
