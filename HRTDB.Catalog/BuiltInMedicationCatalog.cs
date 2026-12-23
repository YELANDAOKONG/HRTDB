using System.Collections.Frozen;
using System.Collections.Immutable;

using HRTDB.Catalog.Presets;
using HRTDB.Domain.Models;

namespace HRTDB.Catalog;

/// <summary>Offline catalog of labeled products for recording medication use.</summary>
public static class BuiltInMedicationCatalog
{
    public static ImmutableArray<MedicationPreset> Entries { get; } =
    [
        .. OralMedicationPresets.Entries,
        .. GelMedicationPresets.Entries,
        .. PatchMedicationPresets.Entries,
        .. ParenteralMedicationPresets.Entries
    ];

    private static readonly FrozenDictionary<string, MedicationPreset> _byCode =
        Entries.ToFrozenDictionary(entry => entry.Code, StringComparer.OrdinalIgnoreCase);

    /// <summary>Looks up an exact product code. Returns null if the code is unknown.</summary>
    public static MedicationPreset? Find(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : _byCode.GetValueOrDefault(code.Trim());

    /// <summary>Matches a product code, a substance code or alias, or a portion of a generic name, brand, or product alias.</summary>
    /// <remarks>A blank query returns all entries; a name may match several strengths.</remarks>
    public static ImmutableArray<MedicationPreset> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Entries;
        }

        var term = query.Trim();
        var substance = MedicationCatalog.Find(term);
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        return [.. Entries.Where(entry =>
            entry.Code.Equals(term, comparison) ||
            (substance is not null && entry.Formulation.Ingredients.Any(ingredient => ingredient.SubstanceCode == substance.Code)) ||
            entry.GenericName.Contains(term, comparison) ||
            entry.BrandName.Contains(term, comparison) ||
            entry.Aliases.Any(alias => alias.Contains(term, comparison)))];
    }
}
