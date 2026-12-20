using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using static HRTDB.Domain.Enums.MedicationDoseUnit;
using static HRTDB.Domain.UnitConversion.LabUnitConverter.MolecularWeights;

namespace HRTDB.Domain.UnitConversion;

public sealed record HormoneMass(string ParentCode, decimal MolecularWeight, decimal ParentMolecularWeight)
{
    public decimal ParentMassMg(decimal compoundMg)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(compoundMg);
        return compoundMg * ParentMolecularWeight / MolecularWeight;
    }
}

public static class MedicationDoseConverter
{
    public static HormoneMass? GetHormoneMass(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        "E1" => new("E1", Estrone, Estrone),
        "E2" => new("E2", Estradiol, Estradiol),
        "E3" => new("E3", Estriol, Estriol),
        "P4" => new("P4", Progesterone, Progesterone),
        "EB" => new("E2", 376.5m, Estradiol),
        "EV" => new("E2", 356.5m, Estradiol),
        "EC" => new("E2", 396.58m, Estradiol),
        "EN" or "EEN" => new("E2", 384.56m, Estradiol),
        "EU" => new("E2", 440.7m, Estradiol),
        "T" => new("T", Testosterone, Testosterone),
        "TC" => new("T", 412.61m, Testosterone),
        "TE" => new("T", 400.59m, Testosterone),
        "TU" => new("T", 456.7m, Testosterone),
        _ => null
    };

    internal static decimal? IngredientMass(decimal quantity, MedicationDoseUnit unit,
        ActiveIngredient ingredient, CompoundInfo formulation)
    {
        decimal? units = (unit, ingredient.PerUnit) switch
        {
            _ when unit == ingredient.PerUnit => quantity,
            (Pumps, Gram) => quantity * formulation.GramsPerPump,
            (Pumps, Ml) => quantity * formulation.MlPerPump,
            (Sachet, Gram) => quantity * formulation.GramsPerSachet,
            _ => null
        };
        return units * ingredient.MilligramsPerUnit();
    }
}
