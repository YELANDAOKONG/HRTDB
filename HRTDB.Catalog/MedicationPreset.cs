using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Catalog;

/// <summary>A read-only template for one labeled formulation and strength.</summary>
public sealed class MedicationPreset
{
    internal MedicationPreset(string code, MedicationCategory category, string brandName,
        string dosageForm, RouteOfAdministration route, CompoundInfo formulation, string labelMarket,
        Uri labelSource, ImmutableArray<string> aliases, decimal? patchReleaseMcgPerDay)
    {
        Code = code;
        SubstanceCode = formulation.Ingredients.Count == 1 ? formulation.Ingredients[0].SubstanceCode : null;
        GenericName = string.Join(" / ", formulation.Ingredients.Select(ingredient => ingredient.SubstanceName));
        Category = category;
        BrandName = brandName;
        DosageForm = dosageForm;
        Route = route;
        Formulation = formulation;
        LabelMarket = labelMarket;
        LabelSource = labelSource;
        Aliases = aliases;
        PatchReleaseMcgPerDay = patchReleaseMcgPerDay;
    }

    /// <summary>Stable local catalog code, independent of medication record IDs.</summary>
    public string Code { get; }
    /// <summary>The active substance code for a single-ingredient product; otherwise null.</summary>
    public string? SubstanceCode { get; }
    public string GenericName { get; }
    public MedicationCategory Category { get; }
    public string BrandName { get; }
    public string DosageForm { get; }
    public RouteOfAdministration Route { get; }
    public CompoundInfo Formulation { get; }
    public decimal? PatchReleaseMcgPerDay { get; }
    /// <summary>ISO 3166-1 alpha-2 code for the cited label (for example, GB for the United Kingdom). It does not identify the product or its country of manufacture.</summary>
    public string LabelMarket { get; }
    public Uri LabelSource { get; }
    public ImmutableArray<string> Aliases { get; }

    /// <summary>Creates an editable medication with a new record ID on every call.</summary>
    public Medication CreateMedication(Guid profileId) => new()
    {
        ProfileId = profileId,
        SubstanceCode = SubstanceCode,
        GenericName = GenericName,
        Category = Category,
        BrandName = BrandName,
        DosageForm = DosageForm,
        CommonRoutes = [Route],
        CompoundInfo = Formulation,
        PatchReleaseMcgPerDay = PatchReleaseMcgPerDay
    };
}
