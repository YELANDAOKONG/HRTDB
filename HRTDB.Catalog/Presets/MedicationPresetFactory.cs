using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using static HRTDB.Domain.Enums.RouteOfAdministration;

namespace HRTDB.Catalog.Presets;

internal static class MedicationPresetFactory
{
    internal static MedicationPreset OralSolid(string code, string substanceCode, string brand, MedicationDoseUnit unit,
        decimal strengthMg, string market, string label, ImmutableArray<string> aliases, string? packageNotes = null) =>
        Create(code, substanceCode, brand, unit.ToString(), Oral, unit, strengthMg, market, label, aliases,
            package: packageNotes is null ? null : new CompoundInfo { Notes = packageNotes });

    internal static MedicationPreset Gel(string code, string substanceCode, string brand, decimal strengthPercent,
        string market, string label, ImmutableArray<string> aliases, decimal? gramsPerPump = null,
        decimal? gramsPerSachet = null, decimal? containerWeightGrams = null) =>
        Create(code, substanceCode, brand, "Gel", TransdermalGel, MedicationDoseUnit.Gram, strengthPercent,
            market, label, aliases, isPercent: true, package: new CompoundInfo
            {
                GramsPerPump = gramsPerPump,
                GramsPerSachet = gramsPerSachet,
                ContainerWeightGrams = containerWeightGrams
            });

    internal static MedicationPreset Patch(string code, string brand, decimal contentMg, decimal? releaseMcgPerDay,
        string market, string label, ImmutableArray<string> aliases) =>
        Create(code, "E2", brand, "Patch", TransdermalPatch, MedicationDoseUnit.Patch, contentMg,
            market, label, aliases, patchReleaseMcgPerDay: releaseMcgPerDay);

    internal static MedicationPreset Injection(string code, string substanceCode, string brand, decimal mgPerMl,
        RouteOfAdministration route, string market, string label, ImmutableArray<string> aliases,
        decimal? containerVolumeMl = null) =>
        Create(code, substanceCode, brand, "Injection solution", route, MedicationDoseUnit.Ml, mgPerMl,
            market, label, aliases, package: new CompoundInfo { ContainerVolumeMl = containerVolumeMl });

    private static PreparationForm? Classify(string form) => form switch
    {
        "Injection solution" => PreparationForm.Solution,
        "Injection suspension" => PreparationForm.Suspension,
        "Powder for injection suspension" => PreparationForm.PowderForSuspension,
        "Gel" => PreparationForm.Gel,
        "Patch" => PreparationForm.Patch,
        "Implant" => PreparationForm.Implant,
        "Tablet" => PreparationForm.Tablet,
        "Capsule" => PreparationForm.Capsule,
        _ => null,
    };

    internal static MedicationPreset Create(string code, string substanceCode, string brand, string dosageForm,
        RouteOfAdministration route, MedicationDoseUnit unit, decimal strength, string market, string label,
        ImmutableArray<string> aliases, bool isPercent = false, CompoundInfo? package = null,
        decimal? patchReleaseMcgPerDay = null)
    {
        var substance = GetSubstance(substanceCode);
        var formulation = (package ?? new CompoundInfo()) with
        {
            Form = package?.Form ?? Classify(dosageForm),
            Vehicle = package?.Vehicle ?? (code == "depo-estradiol-5-mg-per-ml" ? VehicleType.Oil : null),
            Ingredients = [new ActiveIngredient(substance.Name, substance.Code, strength, unit, isPercent)]
        };
        formulation.Validate();
        return new MedicationPreset(code, substance.Category, brand, dosageForm, route, formulation, market,
            new Uri(label), aliases, patchReleaseMcgPerDay);
    }

    internal static string DailyMed(string setId) => $"https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid={setId}";

    internal static MedicationPreset Combination(string code, string brand, string dosageForm, RouteOfAdministration route,
        MedicationDoseUnit unit, string market, string source, ImmutableArray<string> aliases,
        (string SubstanceCode, decimal StrengthMg)[] components)
    {
        var formulation = new CompoundInfo
        {
            Form = Classify(dosageForm),
            Ingredients = [.. components.Select(component =>
            {
                var substance = GetSubstance(component.SubstanceCode);
                return new ActiveIngredient(substance.Name, substance.Code, component.StrengthMg, unit);
            })]
        };
        formulation.Validate();
        return new MedicationPreset(code, MedicationCategory.Other, brand, dosageForm, route, formulation,
            market, new Uri(source), aliases, patchReleaseMcgPerDay: null);
    }

    private static MedicationCatalog.Entry GetSubstance(string substanceCode) =>
        MedicationCatalog.Find(substanceCode)
        ?? throw new InvalidOperationException($"Unknown catalog substance code '{substanceCode}'.");
}
