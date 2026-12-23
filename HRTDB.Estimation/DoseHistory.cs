using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Domain.UnitConversion;

using static HRTDB.Domain.Enums.MedicationEventType;

namespace HRTDB.Estimation;

// Sources: Kira src/engine/registry.ts (coverage reporting), Featherline PkE2ForwardModel.kt
// (per-event contribution), and HRT-Recorder PKcore.swift (label release rather than load).
internal sealed class DoseHistory
{
    private readonly List<ModeledDose> _doses = [];
    private readonly ImmutableArray<DoseDiagnostic>.Builder _diagnostics = ImmutableArray.CreateBuilder<DoseDiagnostic>();
    private readonly double _bodyWeightKg;
    private ExposureGap? _firstGap;
    private DateTimeOffset? _firstAssumedWear;
    private bool _hasUnverifiableHistory;

    public DoseHistory(EstimationRequest request, IEnumerable<MedicationLog> medicationLogs)
    {
        _bodyWeightKg = request.BodyWeightKg;
        var cutoff = request.AsOf;
        var cutoffDate = DateOnly.FromDateTime(cutoff.UtcDateTime);
        var parentCode = request.Hormone == Hormone.Estradiol ? "E2" : "T";
        var entries = medicationLogs.Where(log => log.ProfileId == request.ProfileId)
            .OrderBy(log => log.Date).ThenBy(log => log.Time).ThenBy(log => log.Id).ToArray();
        if (entries.Select(log => log.Id).Distinct().Count() != entries.Length)
        {
            throw new ArgumentException("Provide at most one version of each medication log.", nameof(medicationLogs));
        }

        var starts = entries.Where(log => log.EventType == PatchApplied && log.Status == MedicationStatus.Completed &&
            log.CreatedAt <= cutoff && !(log.ArchivedAt <= cutoff) && log.Date <= cutoffDate && !(At(log) > cutoff))
            .Select(log => log.Id).ToHashSet();
        var removals = entries.Where(log => log.EventType == PatchRemoved && log.StartEventId.HasValue &&
            log.CreatedAt <= cutoff && log.Date <= cutoffDate && !(At(log) > cutoff) &&
            (log.ArchivedAt is not { } archived || archived > cutoff)).ToLookup(log => log.StartEventId!.Value);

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
                if (log.EventType == PatchRemoved && log.Status == MedicationStatus.Completed &&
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

            foreach (var ingredient in ingredients.Where(ingredient => MayContribute(ingredient, parentCode)))
            {
                AddDose(request.Model, log, ingredient, at, removals[log.Id], cutoff);
            }
        }

        Diagnostics = _diagnostics.ToImmutable();
    }

    public ImmutableArray<DoseDiagnostic> Diagnostics { get; }

    public bool IsIncompleteAt(DateTimeOffset at) => _hasUnverifiableHistory || _firstGap?.Affects(at) == true;

    public bool UsesPlannedWearAt(DateTimeOffset at) => _firstAssumedWear <= at;

    public bool CanCalibrateAt(DateTimeOffset at) => !IsIncompleteAt(at) && !UsesPlannedWearAt(at);

    public double At(DateTimeOffset at, double absorption) =>
        _doses.Sum(dose => dose.ConcentrationAt(at, absorption, _bodyWeightKg));

    internal static bool HasUnverifiableVersion(TrackedRecord record, DateTimeOffset cutoff) =>
        record.CreatedAt == default || record.UpdatedAt > cutoff ||
        (record.UpdatedAt != default && record.UpdatedAt < record.CreatedAt);

    private static bool MayContribute(IngredientDose ingredient, string parentCode)
    {
        var code = ingredient.Code;
        var parent = ingredient.Conversion?.ParentCode ?? MedicationDoseConverter.GetHormoneMass(code)?.ParentCode;
        return parent is not null ? parent == parentCode
            : code is null || MedicationCatalog.Find(code) is not { } substance ||
                parentCode == "E2" && (substance.Code is "PEP" or "EMP");
    }

    private void AddDose(EstimationModel model, MedicationLog log, IngredientDose ingredient, DateTimeOffset at,
        IEnumerable<MedicationLog> removals, DateTimeOffset cutoff)
    {
        var code = ingredient.Code?.Trim().ToUpperInvariant();
        if (code == "EEN") code = "EN";
        if (string.IsNullOrEmpty(code))
        {
            RecordGap(log, DoseIssue.UnidentifiedIngredient);
            return;
        }

        var snapshot = log.Snapshot!;
        var parameters = ParameterCatalog.Entries.FirstOrDefault(entry => entry.CompoundCode == code &&
            entry.Route == log.Route && (entry.BrandName is null ||
                MatchesBrand(snapshot, entry.BrandName) &&
                (entry.StrengthMg is null || MatchesStrength(snapshot, code, entry.StrengthUnit, entry.StrengthMg.Value))));
        if (parameters is null ||
            log.EventType != (log.Route == RouteOfAdministration.TransdermalPatch ? PatchApplied : Administration))
        {
            RecordGap(log, DoseIssue.UnsupportedPreparationOrRoute, code);
            return;
        }

        if (log.EventType == PatchApplied)
        {
            AddPatch(log, at, parameters, removals, cutoff);
            return;
        }

        if (log.IsDoseUnknown || log.IsDoseEstimated || ingredient.ActiveEquivalentMg is not > 0)
        {
            RecordGap(log, DoseIssue.UnknownOrEstimatedMass, code);
            return;
        }

        var mass = (double)ingredient.ActiveEquivalentMg.Value;
        if (log.Route == RouteOfAdministration.TransdermalGel)
        {
            AddGel(model, log, at, parameters, mass);
            return;
        }

        if (log.Route == RouteOfAdministration.Sublingual)
        {
            if (log.SublingualDurationMinutes is not > 0)
            {
                RecordGap(log, DoseIssue.MissingSublingualDuration, code);
                return;
            }

            parameters = parameters with { FastFraction = ParameterCatalog.SublingualFraction(log.SublingualDurationMinutes.Value) };
        }
        else if (model == EstimationModel.SingleDepot && ParameterCatalog.IsDepot(log.Route) && parameters.FastFraction < 1)
        {
            // Preserve mean residence time in the upstream depots while dropping one branch.
            var p = parameters;
            parameters = p with { FastFraction = 1, FastRate = 1 / (p.FastFraction / p.FastRate + (1 - p.FastFraction) / p.SlowRate) };
        }

        _doses.Add(new(at, parameters, mass));
    }

    private void AddGel(EstimationModel model, MedicationLog log, DateTimeOffset at, RouteParameters route, double mass)
    {
        var site = log.AdministrationSite?.Trim().ToUpperInvariant();
        var siteFactor = (route.Hormone, site) switch
        {
            (_, "ARM" or "UPPER ARM") => 1,
            (Hormone.Testosterone, "SHOULDER" or "SHOULDERS") => 1,
            (Hormone.Estradiol, "THIGH") => 1,
            (Hormone.Estradiol, "ABDOMEN") => 1.1,
            _ => 0
        };
        if (siteFactor == 0 || log.GelAreaCm2 is <= 0 || log.GelWashAfterHours is < 0)
        {
            RecordGap(log, DoseIssue.UnsupportedGelApplication, route.CompoundCode);
            return;
        }

        if (model != EstimationModel.DualDepotWithLayeredGel || route.Hormone != Hormone.Estradiol)
        {
            if (log.GelWashAfterHours is not null)
            {
                RecordGap(log, DoseIssue.UnsupportedGelApplication, route.CompoundCode);
                return;
            }

            _doses.Add(new(at, route, mass));
            return;
        }

        var product = log.Snapshot!;
        var p = ParameterCatalog.LayeredGels.FirstOrDefault(entry => MatchesBrand(product, entry.BrandName) &&
            MatchesStrength(product, route.CompoundCode, MedicationDoseUnit.Gram, entry.StrengthMgPerGram));
        if (p is null)
        {
            RecordGap(log, DoseIssue.UnsupportedPreparationOrRoute, route.CompoundCode);
            return;
        }

        if (!log.GelAreaCm2.HasValue)
        {
            _diagnostics.Add(new(log.Id, DoseIssue.DefaultGelAreaUsed, route.CompoundCode));
        }

        var gel = GelApplication.Resolve(p, (double?)log.GelAreaCm2 ?? p.ReferenceAreaCm2,
            mass, siteFactor, (double?)log.GelWashAfterHours ?? double.PositiveInfinity);
        _doses.Add(new(at, route, mass, Gel: gel));
    }

    private void AddPatch(MedicationLog log, DateTimeOffset at, RouteParameters parameters,
        IEnumerable<MedicationLog> removals, DateTimeOffset cutoff)
    {
        var code = parameters.CompoundCode;
        var labeledRelease = log.Snapshot!.PatchReleaseMcgPerDay;
        var release = log.PatchReleaseMcgPerDay ?? labeledRelease;
        if (release is not > 0)
        {
            RecordGap(log, DoseIssue.MissingReleaseRate, code);
            return;
        }

        if (parameters.PatchReleaseMcgPerDay is { } required && (labeledRelease != required || release != required))
        {
            RecordGap(log, DoseIssue.UnsupportedPreparationOrRoute, code);
            return;
        }

        var ends = removals.Where(end => end.Status == MedicationStatus.Completed || HasUnverifiableVersion(end, cutoff)).ToArray();
        double wear;
        if (ends.Length == 1 && !HasUnverifiableVersion(ends[0], cutoff) && !ends[0].IsTimestampEstimated &&
            ends[0].MedicationId == log.MedicationId && ends[0].Route == log.Route && At(ends[0]) is { } endAt && endAt > at)
        {
            wear = (endAt - at).TotalHours;
        }
        else if (ends.Length == 0 && log.PlannedWearHours is > 0)
        {
            wear = (double)log.PlannedWearHours.Value;
            _diagnostics.Add(new(log.Id, DoseIssue.PlannedWearUsed, code));
            if (_firstAssumedWear is null || at < _firstAssumedWear)
            {
                _firstAssumedWear = at;
            }
        }
        else
        {
            RecordGap(log, DoseIssue.MissingOrInvalidWearInterval, code);
            return;
        }

        _doses.Add(new(at, parameters, (double)release.Value / 24_000, wear));
    }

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
