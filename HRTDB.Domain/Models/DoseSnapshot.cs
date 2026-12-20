using System.Collections.Immutable;
using HRTDB.Domain.Enums;
using HRTDB.Domain.UnitConversion;

namespace HRTDB.Domain.Models;

/// <summary>Nominal ingredient content. For devices this is loaded mass, independent of release rate.</summary>
public sealed record IngredientDose(string Name, string? Code, decimal? CompoundMassMg,
    HormoneMass? Conversion, decimal? ActiveEquivalentMg);

public sealed record DoseSnapshot(
    Guid MedicationId, string GenericName, string? BrandName, string? SubstanceCode,
    string? DosageForm, bool IsCompounded, CompoundInfo? Formulation, decimal? PatchReleaseMcgPerDay,
    decimal? Quantity, MedicationDoseUnit? Unit, ImmutableList<IngredientDose> Ingredients)
{
    public static DoseSnapshot Capture(Medication product, decimal? quantity, MedicationDoseUnit? unit)
    {
        product.CompoundInfo?.Validate();
        var snapshot = new DoseSnapshot(product.Id, product.GenericName, product.BrandName,
            product.SubstanceCode, product.DosageForm, product.IsCompounded, product.CompoundInfo,
            product.PatchReleaseMcgPerDay, null, null, []);
        return snapshot.WithDose(quantity, unit);
    }

    public DoseSnapshot WithDose(decimal? quantity, MedicationDoseUnit? unit)
    {
        if (quantity is <= 0 || quantity.HasValue != unit.HasValue)
            throw new ArgumentException("Supply a positive quantity and unit together.");

        var results = ImmutableList.CreateBuilder<IngredientDose>();
        var ingredients = Formulation?.Ingredients;
        decimal? directMg = unit switch
        {
            MedicationDoseUnit.Mg => quantity,
            MedicationDoseUnit.Mcg => quantity / 1000m,
            _ => null
        };
        if (ingredients is not { Count: > 0 })
        {
            Add(GenericName, SubstanceCode, directMg);
        }
        else
        {
            if (directMg.HasValue && ingredients.Count > 1)
                throw new ArgumentException("Specify preparation units for a multi-ingredient dose.");

            foreach (var ingredient in ingredients)
            {
                var mass = directMg;
                if (quantity.HasValue && unit.HasValue && !mass.HasValue)
                    mass = MedicationDoseConverter.IngredientMass(quantity.Value, unit.Value, ingredient, Formulation!);
                Add(ingredient.SubstanceName, ingredient.SubstanceCode ?? (ingredients.Count == 1 ? SubstanceCode : null), mass);
            }
        }

        return this with { Quantity = quantity, Unit = unit, Ingredients = results.ToImmutable() };

        void Add(string name, string? code, decimal? mass)
        {
            var conversion = Ingredients.Count > results.Count
                ? Ingredients[results.Count].Conversion
                : MedicationDoseConverter.GetHormoneMass(code);
            results.Add(new(name, code, mass, conversion, mass.HasValue ? conversion?.ParentMassMg(mass.Value) : null));
        }
    }
}
