using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Domain.UnitConversion;
using HRTDB.Estimation.Calibration;
using HRTDB.Estimation.Core;
using HRTDB.Estimation.Diagnostics;
using HRTDB.Estimation.Parameters;

using static HRTDB.Domain.Enums.MedicationEventType;

namespace HRTDB.Estimation.Modeling;

// Sources: Kira src/engine/registry.ts (coverage reporting), Featherline PkE2ForwardModel.kt
// (per-event contribution), and HRT-Recorder PKcore.swift (release rate and loaded mass).
internal sealed class DoseHistory
{
    private readonly List<ModeledDose> _doses = [];
    private readonly ImmutableArray<DoseDiagnostic>.Builder _diagnostics = ImmutableArray.CreateBuilder<DoseDiagnostic>();
    private readonly WeightHistory _weights;
    private readonly bool _useKiraEstradiolVolume;
    private readonly ParameterSet _parameterSet;
    private readonly ILookup<(string CompoundCode, RouteOfAdministration Route), RouteParameters> _routes;
    private readonly IReadOnlyDictionary<(string Compound, RouteOfAdministration Route, Guid? MedicationId), RouteAdjustment> _adjustments;
    private readonly DateTimeOffset? _openPatchWearLimit;
    private ExposureGap? _firstGap;
    private DateTimeOffset? _firstAssumedWear;
    private bool _hasOpenPatchWear;
    private bool _hasUnverifiableHistory;

    public DoseHistory(EstimationRequest request, IEnumerable<MedicationLog> medicationLogs, ParameterSet parameterSet,
        IReadOnlyDictionary<(string Compound, RouteOfAdministration Route, Guid? MedicationId), RouteAdjustment> adjustments)
    {
        _parameterSet = parameterSet;
        _useKiraEstradiolVolume = parameterSet.Info.Id == "Kira" && request.Target == EstimationTarget.Estradiol;
        _routes = parameterSet.EntriesFor(request.Model).Where(entry => entry.Target == request.Target)
            .ToLookup(entry => (entry.CompoundCode, entry.Route));
        _adjustments = adjustments;
        var cutoff = request.AsOf;
        _openPatchWearLimit = request.LimitOpenPatchWearToCutoff ? cutoff : null;
        var cutoffDate = DateOnly.FromDateTime(cutoff.UtcDateTime);
        var parentCode = request.Target switch
        {
            EstimationTarget.Estradiol => "E2",
            EstimationTarget.Testosterone => "T",
            EstimationTarget.CyproteroneAcetate => "CPA",
            EstimationTarget.Bicalutamide => "BICA",
            _ => throw new ArgumentOutOfRangeException(nameof(request)),
        };
        var entries = medicationLogs.Where(log => log.ProfileId == request.ProfileId)
            .OrderBy(log => log.Date).ThenBy(log => log.Time).ThenBy(log => log.Id).ToArray();
        if (entries.Select(log => log.Id).Distinct().Count() != entries.Length)
        {
            throw new ArgumentException("Provide at most one version of each medication log.", nameof(medicationLogs));
        }

        _weights = new WeightHistory(request, entries);
        var starts = entries.Where(log => log.EventType == PatchApplied && log.Status == MedicationStatus.Completed &&
            log.CreatedAt <= cutoff && !(log.ArchivedAt <= cutoff) && log.Date <= cutoffDate && !(At(log) > cutoff))
            .Select(log => log.Id).ToHashSet();
        var removals = entries.Where(log => log.EventType is PatchRemoved or ImplantRemoved && log.StartEventId.HasValue &&
            log.CreatedAt <= cutoff && log.Date <= cutoffDate && !(At(log) > cutoff) &&
            (log.ArchivedAt is not { } archived || archived > cutoff) &&
            (log.Status == MedicationStatus.Completed || HasUnverifiableVersion(log, cutoff)))
            .ToLookup(log => (log.StartEventId!.Value, log.EventType));

        foreach (var log in entries)
        {
            if (log.CreatedAt > cutoff || log.ArchivedAt <= cutoff)
            {
                if (log.CreatedAt > cutoff && log.EventType is not (PatchRemoved or ImplantRemoved) &&
                    log.Date <= cutoffDate && !(At(log) > cutoff))
                {
                    _diagnostics.Add(new(log.Id, DoseIssue.NotAvailableAtCutoff));
                }
                continue;
            }

            // A later edit may have changed even the date, status, or substance.
            if (log.UpdatedAt > cutoff)
            {
                _hasUnverifiableHistory = true;
                _diagnostics.Add(new(log.Id, DoseIssue.VersionUnverifiable));
                continue;
            }

            if (log.Date > cutoffDate || At(log) > cutoff)
            {
                continue;
            }

            if (log.EventType is PatchRemoved or ImplantRemoved)
            {
                if (request.Target is EstimationTarget.Estradiol or EstimationTarget.Testosterone &&
                    log.EventType == PatchRemoved && log.Status == MedicationStatus.Completed &&
                    !HasUnverifiableVersion(log, cutoff) &&
                    (log.StartEventId is not { } startId || !starts.Contains(startId)))
                {
                    _hasUnverifiableHistory = true;
                    _diagnostics.Add(new(log.Id, DoseIssue.UnmatchedRemoval));
                }
                continue;
            }

            var ingredients = log.Snapshot?.Ingredients;
            if (ingredients is { Count: > 0 } && ingredients.All(ingredient =>
                !MayContribute(ingredient, parentCode)))
            {
                continue;
            }

            if (HasUnverifiableVersion(log, cutoff))
            {
                RecordGap(log, DoseIssue.VersionUnverifiable);
                continue;
            }

            if (log.Status != MedicationStatus.Completed)
            {
                continue;
            }

            if (At(log) is not { } at || log.IsTimestampEstimated)
            {
                RecordGap(log, DoseIssue.UnknownOrEstimatedTime);
                continue;
            }

            if (ingredients is not { Count: > 0 })
            {
                RecordGap(log, DoseIssue.MissingDoseSnapshot);
                continue;
            }

            var removalType = log.EventType == ImplantInserted ? ImplantRemoved : PatchRemoved;
            var linkedRemovals = removals[(log.Id, removalType)];
            foreach (var ingredient in ingredients.Where(ingredient => MayContribute(ingredient, parentCode)))
            {
                AddDose(request.Model, log, ingredient, at, linkedRemovals, cutoff);
            }
        }

        Diagnostics = _diagnostics.ToImmutable();
    }

    public ImmutableArray<DoseDiagnostic> Diagnostics { get; }

    public ImmutableArray<AppliedDoseParameters> GetAppliedParameters(CalibrationSnapshot snapshot) =>
        [.. _doses.Select(dose =>
        {
            var route = dose.Parameters.Route;
            var absorption = snapshot.Summary.Estimates.FirstOrDefault(p =>
                p.Parameter == "Absorption" && (p.Route is null || p.Route == route))?.Multiplier ?? snapshot.Fit.DepotAbsorption;
            var clearance = snapshot.Summary.Estimates.FirstOrDefault(p =>
                p.Parameter == "Clearance" && (p.Route is null || p.Route == route))?.Multiplier ?? 1;
            return dose.GetAppliedParameters(absorption, clearance);
        })];

    public bool IsIncompleteAt(DateTimeOffset at) =>
        _hasUnverifiableHistory || _firstGap?.Affects(at) == true || (_hasOpenPatchWear && at > _openPatchWearLimit);

    public bool UsesPlannedWearAt(DateTimeOffset at) => _firstAssumedWear <= at;

    public bool CanCalibrateAt(DateTimeOffset at) => !IsIncompleteAt(at) && !UsesPlannedWearAt(at);

    internal RouteOfAdministration[] Routes => _doses.Select(dose => dose.Parameters.Route).Distinct().Order().ToArray();

    internal double Contribution(DateTimeOffset at, RouteOfAdministration? route, double absorption, double clearance)
    {
        var weight = VolumeWeightAt(at);
        return _doses.Where(dose => route is null || dose.Parameters.Route == route)
            .Sum(dose => dose.ConcentrationAt(at, absorption, weight, clearance));
    }

    public double At(DateTimeOffset at, double absorption)
    {
        var weight = VolumeWeightAt(at);
        return _doses.Sum(dose => dose.ConcentrationAt(at, absorption, weight));
    }

    public bool HasDepotContributionAt(DateTimeOffset at) => _doses.Any(dose =>
        ParameterCatalog.IsDepot(dose.Parameters.Route) && dose.ConcentrationAt(at, 1, VolumeWeightAt(at)) > 0);

    private double VolumeWeightAt(DateTimeOffset at)
    {
        const double floorKg = 45;
        const double blendKg = 3;
        var kg = _weights.At(at);
        if (!_useKiraEstradiolVolume || kg >= floorKg + blendKg)
        {
            return kg;
        }
        if (kg <= floorKg)
        {
            return floorKg;
        }

        // Kira src/pk/kernels.ts: match the floor's zero slope and the linear branch's unit slope.
        var u = (kg - floorKg) / blendKg;
        return floorKg + blendKg * (2 * u * u - u * u * u);
    }

    internal static bool HasUnverifiableVersion(TrackedRecord record, DateTimeOffset cutoff) =>
        record.CreatedAt == default || record.UpdatedAt > cutoff ||
        (record.UpdatedAt != default && record.UpdatedAt < record.CreatedAt);

    private static bool MayContribute(IngredientDose ingredient, string parentCode)
    {
        var code = ingredient.Code;
        var parent = ingredient.Conversion?.ParentCode ?? MedicationDoseConverter.GetHormoneMass(code)?.ParentCode;
        return parent is not null ? parent == parentCode
            : code is null || MedicationCatalog.Find(code) is not { } substance ||
                substance.Code == parentCode || parentCode == "E2" && (substance.Code is "PEP" or "EMP");
    }

    private void AddDose(EstimationModel model, MedicationLog log, IngredientDose ingredient, DateTimeOffset at,
        IEnumerable<MedicationLog> removals, DateTimeOffset cutoff)
    {
        var code = ParameterCatalog.CanonicalCompoundCode(ingredient.Code);
        if (string.IsNullOrEmpty(code))
        {
            RecordGap(log, DoseIssue.UnidentifiedIngredient);
            return;
        }

        var snapshot = log.Snapshot!;
        var parameters = _routes[(code, log.Route)].FirstOrDefault(entry =>
            (entry.BrandName is null || MatchesBrand(snapshot, entry.BrandName)) &&
            (entry.StrengthMg is null || MatchesStrength(snapshot, code, entry.StrengthUnit, entry.StrengthMg.Value)) &&
            (entry.PatchReleaseMcgPerDay is not { } required ||
                snapshot.PatchReleaseMcgPerDay == required &&
                (log.Administration.Patch?.ReleaseMcgPerDay ?? required) == required));
        var expectedEvent = log.Route switch
        {
            RouteOfAdministration.TransdermalPatch => PatchApplied,
            RouteOfAdministration.Implant => ImplantInserted,
            _ => Administration,
        };
        if (parameters is null || log.EventType != expectedEvent)
        {
            RecordGap(log, DoseIssue.UnsupportedPreparationOrRoute, code);
            return;
        }

        var adjustment = _adjustments.GetValueOrDefault((code, log.Route, log.MedicationId))
            ?? _adjustments.GetValueOrDefault((code, log.Route, null));
        parameters = adjustment?.Apply(parameters) ?? parameters;
        var vehicle = snapshot.Formulation?.Vehicle;
        var form = snapshot.Formulation?.Form;
        if (vehicle?.IsBuiltIn() == false)
        {
            _diagnostics.Add(new(log.Id, DoseIssue.UnrecognizedVehicle, code));
        }
        if (form?.IsBuiltIn() == false)
        {
            _diagnostics.Add(new(log.Id, DoseIssue.UnrecognizedPreparationForm, code));
        }
        if (log.EventType == PatchApplied)
        {
            AddPatch(log, at, parameters, ingredient.ActiveEquivalentMg, removals, cutoff, adjustment);
            return;
        }

        var amount = parameters.Target is EstimationTarget.CyproteroneAcetate or EstimationTarget.Bicalutamide
            ? ingredient.CompoundMassMg : ingredient.ActiveEquivalentMg;
        if (log.IsDoseUnknown || log.IsDoseEstimated || amount is not > 0)
        {
            RecordGap(log, DoseIssue.UnknownOrEstimatedMass, code);
            return;
        }

        if (parameters.RequiresOilVehicle)
        {
            if ((vehicle?.IsBuiltIn() == true && vehicle != VehicleType.Oil) ||
                (form?.IsBuiltIn() == true && form != PreparationForm.Solution) ||
                (vehicle == null && (snapshot.MedicationId != null || snapshot.Formulation?.VehicleOrBase != null)))
            {
                RecordGap(log, DoseIssue.UnsupportedPreparationOrRoute, code);
                return;
            }
            if (vehicle != VehicleType.Oil)
            {
                _diagnostics.Add(new(log.Id, DoseIssue.AssumedOilVehicle, code));
            }
        }

        var mass = (double)amount.Value;
        if (parameters.DefaultImplantReleaseHours is { } releaseHours)
        {
            AddImplant(model, log, at, parameters, mass, releaseHours, removals, cutoff, adjustment);
            return;
        }

        if (log.Route == RouteOfAdministration.TransdermalGel)
        {
            AddGel(model, log, at, parameters, mass, adjustment);
            return;
        }

        if (log.Route == RouteOfAdministration.Sublingual)
        {
            var input = log.EstimationInputs.SingleOrDefault(i => i.AlgorithmId == model.ToString() && i.Name == "FastFraction");
            if (input != null)
            {
                if (input.Unit is not (null or "1") || input.Value is < 0 or > 1 || parameters.SlowRate <= 0)
                {
                    throw new ArgumentException("Invalid single-dose FastFraction.");
                }
                parameters = parameters with { FastFraction = (double)input.Value };
            }
            else if (adjustment?.FastFraction is null)
            {
                if (log.Administration.Sublingual is not { DurationMinutes: > 0 } hold)
                {
                    RecordGap(log, DoseIssue.MissingSublingualDuration, code);
                    return;
                }
                if ((parameters.SublingualHoldTiers ?? _parameterSet.Sublingual) is { } tiers)
                {
                    parameters = parameters with { FastFraction = tiers.FractionAt(hold.DurationMinutes) };
                }
            }

            _diagnostics.Add(new(log.Id, DoseIssue.UncertainSublingualExposure, code));
        }
        else if (model == EstimationModel.SingleDepot && ParameterCatalog.IsDepot(log.Route) && parameters.FastFraction < 1)
        {
            // Preserve mean residence time in the upstream depots while dropping one branch.
            var p = parameters;
            var meanResidence = p.FastFraction == 0 ? 1 / p.SlowRate
                : p.FastFraction / p.FastRate + (1 - p.FastFraction) / p.SlowRate;
            parameters = p with { FastFraction = 1, FastRate = 1 / meanResidence, SlowRate = 0, SlowExposure = 0 };
        }

        if (code == "EU" && log.Route == RouteOfAdministration.IntramuscularInjection)
        {
            _diagnostics.Add(new(log.Id, DoseIssue.ExperimentalDepotPrior, code));
        }

        _doses.Add(new(log.Id, at, parameters, mass, Adjustment: adjustment));
    }

    private void AddGel(EstimationModel model, MedicationLog log, DateTimeOffset at, RouteParameters route,
        double mass, RouteAdjustment? adjustment)
    {
        var site = log.Administration.Site?.Region;
        var siteFactor = site == BodyRegion.Arm || site == BodyRegion.UpperArm ||
            (route.Target == EstimationTarget.Testosterone && site == BodyRegion.Shoulder) ||
            (route.Target == EstimationTarget.Estradiol && site == BodyRegion.Thigh)
            ? 1 : route.Target == EstimationTarget.Estradiol && site == BodyRegion.Abdomen ? 1.1 : 0;
        var details = log.Administration.Gel;
        var topical = details?.CoApplied;
        var exposure = 1d;
        if (topical != null && topical != TopicalProduct.None)
        {
            // Only these reference sets define co-application factors (vendor pk.ts).
            if (_parameterSet.Info.Id is ("Kira" or "Transmtf") &&
                (topical == TopicalProduct.Sunscreen || topical == TopicalProduct.Moisturizer))
            {
                exposure = topical == TopicalProduct.Sunscreen ? .84 : 1.38;
            }
            else
            {
                _diagnostics.Add(new(log.Id, DoseIssue.UnmodeledTopicalProduct, route.CompoundCode));
            }
        }
        if (_parameterSet.Info.Id == "Oyama" && route.CompoundCode == "E2" && site == BodyRegion.Scrotum)
        {
            // Oyama's e2_gel_scrotal is 0.25 versus 0.05 for arm and thigh.
            siteFactor = 1;
            exposure = 5;
        }
        if (site != null && siteFactor == 0)
        {
            _diagnostics.Add(new(log.Id, DoseIssue.UnrecognizedApplicationSite, route.CompoundCode));
            siteFactor = 1;
        }
        if (siteFactor == 0 || details?.AreaCm2 is <= 0 || details?.WashAfterHours is < 0)
        {
            RecordGap(log, DoseIssue.UnsupportedGelApplication, route.CompoundCode);
            return;
        }

        if (model != EstimationModel.DualDepotWithLayeredGel || route.Target != EstimationTarget.Estradiol)
        {
            if (details?.WashAfterHours is not null)
            {
                RecordGap(log, DoseIssue.UnsupportedGelApplication, route.CompoundCode);
                return;
            }

            _doses.Add(new(log.Id, at, route, mass, Adjustment: adjustment, TopicalExposure: exposure));
            return;
        }

        var product = log.Snapshot!;
        var p = _parameterSet.LayeredGels.FirstOrDefault(entry => MatchesBrand(product, entry.BrandName) &&
            MatchesStrength(product, route.CompoundCode, MedicationDoseUnit.Gram, entry.StrengthMgPerGram));
        if (p is null)
        {
            RecordGap(log, DoseIssue.UnsupportedPreparationOrRoute, route.CompoundCode);
            return;
        }

        if (details?.AreaCm2 is null)
        {
            _diagnostics.Add(new(log.Id, DoseIssue.DefaultGelAreaUsed, route.CompoundCode));
        }

        var gel = GelApplication.Resolve(p, (double?)details?.AreaCm2 ?? p.ReferenceAreaCm2,
            mass, siteFactor, (double?)details?.WashAfterHours, adjustment);
        _diagnostics.Add(new(log.Id, DoseIssue.UncertainLayeredGelExposure, route.CompoundCode));
        _doses.Add(new(log.Id, at, route, mass, Gel: gel, Adjustment: adjustment, TopicalExposure: exposure));
    }

    private void AddPatch(MedicationLog log, DateTimeOffset at, RouteParameters parameters, decimal? loadMg,
        IEnumerable<MedicationLog> removals, DateTimeOffset cutoff, RouteAdjustment? adjustment)
    {
        var code = parameters.CompoundCode;
        var labeledRelease = log.Snapshot!.PatchReleaseMcgPerDay;
        var release = log.Administration.Patch?.ReleaseMcgPerDay ?? labeledRelease;
        double amount;
        if (release is > 0)
        {
            amount = (double)release.Value / 24_000;
            parameters = parameters with { FastRate = 0 };
        }
        else if (release is null && loadMg is > 0 && parameters.FastRate > 0)
        {
            if (log.IsDoseUnknown || log.IsDoseEstimated)
            {
                RecordGap(log, DoseIssue.UnknownOrEstimatedMass, code);
                return;
            }
            amount = (double)loadMg.Value;
        }
        else
        {
            RecordGap(log, DoseIssue.MissingReleaseRate, code);
            return;
        }

        var ends = removals.ToArray();
        double? wear;
        if (ends.Length == 1 && DeviceRemovalAt(log, ends[0], cutoff) is { } endAt && endAt > at)
        {
            wear = (endAt - at).TotalHours;
        }
        else if (ends.Length == 0 && log.Administration.Patch?.PlannedWearHours is > 0)
        {
            wear = (double)log.Administration.Patch.PlannedWearHours.Value;
            _diagnostics.Add(new(log.Id, DoseIssue.PlannedWearUsed, code));
            if (_firstAssumedWear is null || at < _firstAssumedWear)
            {
                _firstAssumedWear = at;
            }
        }
        else if (ends.Length == 0 && log.Administration.Patch?.PlannedWearHours is null)
        {
            wear = null;
            _hasOpenPatchWear = true;
            _diagnostics.Add(new(log.Id, DoseIssue.PatchWearOpen, code));
        }
        else
        {
            RecordGap(log, DoseIssue.MissingOrInvalidWearInterval, code);
            return;
        }

        if (release is null)
        {
            _diagnostics.Add(new(log.Id, DoseIssue.PatchLoadUsed, code));
        }
        var deliveryHours = wear ?? (_openPatchWearLimit - at)?.TotalHours ?? double.PositiveInfinity;
        _doses.Add(new(log.Id, at, parameters, amount, deliveryHours,
            Adjustment: adjustment, OpenWear: wear is null));
    }

    private void AddImplant(EstimationModel model, MedicationLog log, DateTimeOffset at, RouteParameters parameters,
        double mass, double releaseHours, IEnumerable<MedicationLog> removals, DateTimeOffset cutoff, RouteAdjustment? adjustment)
    {
        var input = log.EstimationInputs.SingleOrDefault(i => i.AlgorithmId == model.ToString() && i.Name == "ImplantReleaseHours");
        if (input is not null)
        {
            if (input.Unit is not (null or "h") || input.Value <= 0)
            {
                throw new ArgumentException("ImplantReleaseHours must be positive and measured in hours.", nameof(log));
            }
            releaseHours = (double)input.Value;
        }

        var deliveryHours = releaseHours;
        var ends = removals.ToArray();
        if (ends.Length > 0)
        {
            if (ends.Length != 1 || DeviceRemovalAt(log, ends[0], cutoff) is not { } endAt || endAt < at)
            {
                RecordGap(log, DoseIssue.MissingOrInvalidWearInterval, parameters.CompoundCode);
                return;
            }

            // Removal discards the remaining load rather than increasing the original release rate.
            deliveryHours = Math.Min(deliveryHours, (endAt - at).TotalHours);
        }

        _doses.Add(new(log.Id, at, parameters, mass, WearHours: deliveryHours, Adjustment: adjustment,
            ImplantInputMgPerHour: mass / releaseHours));
    }

    private static DateTimeOffset? DeviceRemovalAt(MedicationLog start, MedicationLog end, DateTimeOffset cutoff) =>
        !HasUnverifiableVersion(end, cutoff) && !end.IsTimestampEstimated &&
            end.MedicationId == start.MedicationId && end.Route == start.Route ? At(end) : null;

    private void RecordGap(MedicationLog log, DoseIssue issue, string? code = null)
    {
        _diagnostics.Add(new(log.Id, issue, code));
        var time = log.IsTimestampEstimated ? null : log.Time;
        if (_firstGap is not { } gap || log.Date < gap.Date ||
            log.Date == gap.Date && (time is null || gap.Time is { } oldTime && time < oldTime))
        {
            _firstGap = new(log.Date, time);
        }
    }

    private static DateTimeOffset? At(MedicationLog log) => log.Time is { } time
        ? new DateTimeOffset(log.Date, time, TimeSpan.Zero) : null;

    private static bool MatchesBrand(DoseSnapshot snapshot, string brand) => !snapshot.IsCompounded &&
        string.Equals(snapshot.BrandName?.Trim(), brand, StringComparison.OrdinalIgnoreCase) && snapshot.Ingredients.Count == 1;

    private static bool MatchesStrength(DoseSnapshot snapshot, string code, MedicationDoseUnit? unit, decimal strength) =>
        snapshot.Formulation?.Ingredients is { Count: 1 } ingredients &&
        string.Equals(ingredients[0].SubstanceCode ?? snapshot.SubstanceCode, code, StringComparison.OrdinalIgnoreCase) &&
        ingredients[0].PerUnit == unit && ingredients[0].MilligramsPerUnit() == strength;
}
