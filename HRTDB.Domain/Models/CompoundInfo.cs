using System.Collections.Immutable;
using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>Label and packaging data shared by manufactured and compounded preparations.</summary>
public sealed record CompoundInfo
{
    public string? VehicleOrBase { get; init; }
    public string? BatchInfo { get; init; }
    public string? Notes { get; init; }
    public decimal? GramsPerPump { get; init; }
    public decimal? MlPerPump { get; init; }
    public decimal? GramsPerSachet { get; init; }
    public decimal? ContainerVolumeMl { get; init; }
    public decimal? ContainerWeightGrams { get; init; }
    public ImmutableList<ActiveIngredient> Ingredients { get; init; } = [];

    public void Validate()
    {
        if (GramsPerPump is <= 0 || MlPerPump is <= 0 || GramsPerSachet is <= 0 ||
            ContainerVolumeMl is <= 0 || ContainerWeightGrams is <= 0)
            throw new ArgumentException("Package quantities must be positive.");

        decimal totalMgPerGram = 0;
        foreach (var ingredient in Ingredients)
        {
            if (string.IsNullOrWhiteSpace(ingredient.SubstanceName) || ingredient.Strength <= 0 ||
                !Enum.IsDefined(ingredient.PerUnit) ||
                ingredient.PerUnit is MedicationDoseUnit.Mg or MedicationDoseUnit.Mcg)
                throw new ArgumentException("An ingredient requires a name, positive strength and preparation unit.");

            if (ingredient.IsPercent && ingredient.PerUnit is not (MedicationDoseUnit.Gram or MedicationDoseUnit.Ml))
                throw new ArgumentException("Percentage strengths require a gram or mL basis.");
            if (ingredient.PerUnit == MedicationDoseUnit.Gram)
                totalMgPerGram += ingredient.MilligramsPerUnit();
        }

        if (totalMgPerGram > 1000m)
            throw new ArgumentException("Combined ingredient weight exceeds 100%.");
    }
}
