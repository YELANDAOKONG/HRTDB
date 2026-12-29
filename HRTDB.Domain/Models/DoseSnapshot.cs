using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Domain.UnitConversion;

namespace HRTDB.Domain.Models;

public sealed record DoseSnapshot(
    Guid? MedicationId, string GenericName, string? BrandName, string? SubstanceCode,
    string? DosageForm, bool IsCompounded, CompoundInfo? Formulation, decimal? PatchReleaseMcgPerDay,
    decimal? Quantity, MedicationDoseUnit? Unit, IReadOnlyList<IngredientDose> Ingredients)
{
    private DoseSnapshot() : this(null, string.Empty, null, null, null, false, null, null, null, null, []) { }

    private List<IngredientDose> _ingredients = OrderedCopy(Ingredients);
    public IReadOnlyList<IngredientDose> Ingredients
    {
        get => _ingredients.OrderBy(i => i.Position).ToArray();
        init => _ingredients = OrderedCopy(value);
    }

    private static List<IngredientDose> OrderedCopy(IEnumerable<IngredientDose> values) =>
        [.. values.Select((item, index) => item with
        {
            Position = index,
            Conversion = item.Conversion is null ? null : item.Conversion with { },
        })];

    internal DoseSnapshot Copy() => this with { Formulation = Formulation?.Copy(), Ingredients = Ingredients };

    public void Validate()
    {
        Formulation?.Validate();
        var values = Ingredients;
        if (values.Count == 0 || PatchReleaseMcgPerDay is <= 0 || values.Any(item =>
            item.Conversion is { MolecularWeight: <= 0 } or { ParentMolecularWeight: <= 0 } ||
            item.ActiveEquivalentMg != (item.CompoundMassMg.HasValue
                ? item.Conversion?.ParentMassMg(item.CompoundMassMg.Value) : null)) ||
            !values.SequenceEqual(WithDose(Quantity, Unit).Ingredients))
        {
            throw new ArgumentException("The snapshot does not match its formulation or conversion.");
        }
    }

    public string? ProductCode { get; init; }

    public static DoseSnapshot Capture(Medication product, decimal? quantity, MedicationDoseUnit? unit)
    {
        product.CompoundInfo?.Validate();
        var snapshot = new DoseSnapshot(product.Id, product.GenericName, product.BrandName,
            product.SubstanceCode, product.DosageForm, product.IsCompounded, product.CompoundInfo,
            product.PatchReleaseMcgPerDay, null, null, [])
        {
            ProductCode = product.ProductCode,
        };
        return snapshot.WithDose(quantity, unit);
    }

    internal static DoseSnapshot CaptureDevice(DeviceContent content, MedicationDoseUnit unit, decimal? release)
    {
        if (string.IsNullOrWhiteSpace(content.Name) || content.LoadedMassMg is <= 0 ||
            unit is not (MedicationDoseUnit.Patch or MedicationDoseUnit.Implant))
        {
            throw new ArgumentException("Invalid device content.", nameof(content));
        }

        var ingredient = CreateIngredient(content.Name, content.Code, content.LoadedMassMg,
            MedicationDoseConverter.GetHormoneMass(content.Code));
        return new DoseSnapshot(null, content.Name, null, content.Code, null, false, null, release,
            1, unit, [ingredient]);
    }

    internal static DoseSnapshot CaptureDirect(CompoundInfo formulation, decimal quantity, MedicationDoseUnit unit)
    {
        ArgumentNullException.ThrowIfNull(formulation);
        var snapshot = new DoseSnapshot(null, string.Join(" / ", formulation.Ingredients.Select(item => item.SubstanceName)),
            null, formulation.Ingredients.Count == 1 ? formulation.Ingredients[0].SubstanceCode : null,
            null, false, formulation, null, null, null, []);
        return snapshot.WithDose(quantity, unit);
    }

    internal static DoseSnapshot CaptureDirect(IEnumerable<IngredientAmount> amounts)
    {
        ArgumentNullException.ThrowIfNull(amounts);
        var ingredients = amounts.Select(amount =>
        {
            if (string.IsNullOrWhiteSpace(amount.Name) || amount.MassMg <= 0)
            {
                throw new ArgumentException("Each ingredient requires a name and positive mass.", nameof(amounts));
            }

            return CreateIngredient(amount.Name, amount.Code, amount.MassMg, MedicationDoseConverter.GetHormoneMass(amount.Code));
        }).ToImmutableList();
        if (ingredients.Count == 0)
        {
            throw new ArgumentException("A direct dose requires at least one ingredient.", nameof(amounts));
        }

        return new DoseSnapshot(null, string.Join(" / ", ingredients.Select(item => item.Name)), null,
            ingredients.Count == 1 ? ingredients[0].Code : null, null, false, null, null, null, null, ingredients);
    }

    public DoseSnapshot WithDose(decimal? quantity, MedicationDoseUnit? unit)
    {
        if (quantity is <= 0 || quantity.HasValue != unit.HasValue)
        {
            throw new ArgumentException("Supply a positive quantity and unit together.", nameof(quantity));
        }

        if (MedicationId is null)
        {
            if (Formulation is null)
            {
                if (Unit is MedicationDoseUnit.Patch or MedicationDoseUnit.Implant && unit == Unit &&
                    quantity == 1 && Quantity == 1 && Ingredients.Count == 1 &&
                    !string.IsNullOrWhiteSpace(Ingredients[0].Name) && Ingredients[0].CompoundMassMg is not <= 0)
                {
                    return this;
                }
                if (quantity.HasValue || Quantity.HasValue || Unit.HasValue || Ingredients.Count == 0 ||
                    Ingredients.Any(item => string.IsNullOrWhiteSpace(item.Name) || item.CompoundMassMg is null or <= 0))
                {
                    throw new InvalidOperationException("An ingredient-mass dose must contain positive masses and no preparation quantity.");
                }

                return this;
            }

            Formulation.Validate();
            if (!quantity.HasValue || unit is MedicationDoseUnit.Mg or MedicationDoseUnit.Mcg
                or MedicationDoseUnit.Patch or MedicationDoseUnit.Implant || Formulation.Ingredients.Count == 0)
            {
                throw new ArgumentException("A direct formulation dose requires an administered preparation quantity and matching units.", nameof(unit));
            }
        }

        var results = ImmutableList.CreateBuilder<IngredientDose>();
        var ingredients = Formulation?.Ingredients;
        var original = Ingredients;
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
            {
                throw new ArgumentException("Specify preparation units for a multi-ingredient dose.", nameof(unit));
            }

            foreach (var ingredient in ingredients)
            {
                var mass = directMg;
                if (quantity.HasValue && unit.HasValue && !mass.HasValue)
                {
                    mass = MedicationDoseConverter.IngredientMass(quantity.Value, unit.Value, ingredient, Formulation!);
                }
                Add(ingredient.SubstanceName, ingredient.SubstanceCode ?? (ingredients.Count == 1 ? SubstanceCode : null), mass);
            }
        }

        if (MedicationId is null && results.Any(item => !item.CompoundMassMg.HasValue))
        {
            throw new ArgumentException("The administered quantity cannot be converted for every ingredient.", nameof(unit));
        }

        return this with { Formulation = Formulation?.Copy(), Quantity = quantity, Unit = unit, Ingredients = results.ToImmutable() };

        void Add(string name, string? code, decimal? mass)
        {
            var conversion = original.Count > results.Count
                ? original[results.Count].Conversion
                : MedicationDoseConverter.GetHormoneMass(code);
            results.Add(CreateIngredient(name, code, mass, conversion));
        }
    }

    private static IngredientDose CreateIngredient(string name, string? code, decimal? mass, HormoneMass? conversion) =>
        new(name, code, mass, conversion, mass.HasValue ? conversion?.ParentMassMg(mass.Value) : null);
}
