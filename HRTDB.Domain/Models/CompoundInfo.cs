using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>Label and packaging data shared by manufactured and compounded preparations.</summary>
public sealed record CompoundInfo
{
    public PreparationForm? Form { get; init; }
    public string? FormName { get; init; }
    public VehicleType? Vehicle { get; init; }
    public string? VehicleOrBase { get; init; }
    public string? Notes { get; init; }
    public decimal? GramsPerPump { get; init; }
    public decimal? MlPerPump { get; init; }
    public decimal? GramsPerSachet { get; init; }
    public decimal? ContainerVolumeMl { get; init; }
    public decimal? ContainerWeightGrams { get; init; }
    private List<ActiveIngredient> _ingredients = [];
    public IReadOnlyList<ActiveIngredient> Ingredients
    {
        get => _ingredients.OrderBy(i => i.Position).ToArray();
        init => _ingredients = [.. value.Select((item, index) => item with { Position = index })];
    }

    public CompoundInfo Copy() => this with { Ingredients = Ingredients };

    public bool Equals(CompoundInfo? other) => other is not null && Form == other.Form &&
        FormName == other.FormName && Vehicle == other.Vehicle && VehicleOrBase == other.VehicleOrBase &&
        Notes == other.Notes && GramsPerPump == other.GramsPerPump && MlPerPump == other.MlPerPump &&
        GramsPerSachet == other.GramsPerSachet && ContainerVolumeMl == other.ContainerVolumeMl &&
        ContainerWeightGrams == other.ContainerWeightGrams && Ingredients.SequenceEqual(other.Ingredients);

    public override int GetHashCode() => HashCode.Combine(Form, Vehicle, VehicleOrBase, _ingredients.Count);

    public void Validate()
    {
        if (FormName != null && (Form == null || string.IsNullOrWhiteSpace(FormName)))
        {
            throw new ArgumentException("A form name requires a preparation form.");
        }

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
