using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Domain.UnitConversion;
using static HRTDB.Domain.Enums.MedicationDoseUnit;

namespace HRTDB.Domain.Tests.UnitConversion;

public sealed class MedicationDoseConverterTests
{
    public static TheoryData<string, string, decimal, decimal> HormoneMappings => new()
    {
        { "E1", "E1", 270.37m, 270.37m },
        { "E2", "E2", 272.38m, 272.38m },
        { "E3", "E3", 288.38m, 288.38m },
        { "P4", "P4", 314.46m, 314.46m },
        { "EB", "E2", 376.5m, 272.38m },
        { "EV", "E2", 356.5m, 272.38m },
        { "EC", "E2", 396.58m, 272.38m },
        { "EN", "E2", 384.56m, 272.38m },
        { "EEN", "E2", 384.56m, 272.38m },
        { "EU", "E2", 440.7m, 272.38m },
        { "T", "T", 288.42m, 288.42m },
        { "TC", "T", 412.61m, 288.42m },
        { "TE", "T", 400.59m, 288.42m },
        { "TU", "T", 456.7m, 288.42m },
    };

    public static TheoryData<string, decimal, decimal> ParentMassCases => new()
    {
        { "EV", 3.565m, 2.7238m },
        { "TC", 41.261m, 28.842m },
        { "E2", 0.125m, 0.125m },
        { "EV", 0m, 0m },
    };

    public static TheoryData<MedicationDoseUnit, MedicationDoseUnit, decimal, bool, decimal?> IngredientMassCases => new()
    {
        { Ml, Ml, 1.25m, false, 6.25m },
        { Tablet, Tablet, 0.5m, false, 2.5m },
        { Gram, Gram, 0.25m, true, 12.5m },
        { Pumps, Pumps, 1.5m, false, 7.5m },
        { Pumps, Gram, 1.5m, true, 37.5m },
        { Pumps, Ml, 2m, false, 12.5m },
        { Sachet, Gram, 0.5m, false, 7.5m },
        { Ml, Ml, 0m, false, 0m },
        { Gram, Ml, 1m, false, null },
        { Gram, Pumps, 1m, false, null },
        { Sachet, Ml, 1m, false, null },
        { InternationalUnit, Mg, 1m, false, null },
    };

    [Theory]
    [MemberData(nameof(HormoneMappings))]
    public void GetHormoneMass_KnownCode_ReturnsExpectedParentAndMolecularWeights(
        string code, string parentCode, decimal molecularWeight, decimal parentMolecularWeight)
    {
        Assert.Equal(new HormoneMass(parentCode, molecularWeight, parentMolecularWeight),
            MedicationDoseConverter.GetHormoneMass(code));
    }

    [Theory]
    [InlineData(" \tev\n", "EV")]
    [InlineData("eEn", "EN")]
    public void GetHormoneMass_MixedCaseOrWhitespace_NormalizesCode(string input, string canonicalCode)
    {
        var expected = Assert.IsType<HormoneMass>(MedicationDoseConverter.GetHormoneMass(canonicalCode));

        Assert.Equal(expected, MedicationDoseConverter.GetHormoneMass(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    [InlineData("E2-unknown")]
    [InlineData("Estradiol")]
    public void GetHormoneMass_MissingOrUnknownCode_ReturnsNull(string? code)
    {
        Assert.Null(MedicationDoseConverter.GetHormoneMass(code));
    }

    [Theory]
    [MemberData(nameof(ParentMassCases))]
    public void ParentMassMg_CompoundMass_ReturnsExpectedEquivalent(string code, decimal compoundMg, decimal expected)
    {
        var conversion = Assert.IsType<HormoneMass>(MedicationDoseConverter.GetHormoneMass(code));

        Assert.Equal(expected, conversion.ParentMassMg(compoundMg));
    }

    [Fact]
    public void ParentMassMg_NegativeMass_RejectsInput()
    {
        var conversion = new HormoneMass("test", 2m, 1m);

        Assert.Throws<ArgumentOutOfRangeException>("compoundMg", () => conversion.ParentMassMg(-0.01m));
    }

    [Theory]
    [MemberData(nameof(IngredientMassCases))]
    public void IngredientMass_UsesLabelStrengthAndMatchingPreparationBasis(
        MedicationDoseUnit doseUnit, MedicationDoseUnit ingredientUnit, decimal quantity, bool isPercent,
        decimal? expected)
    {
        const decimal Strength = 5m;
        var ingredient = new ActiveIngredient("Test ingredient", null, Strength, ingredientUnit, isPercent);
        var formulation = new CompoundInfo { GramsPerPump = 0.5m, MlPerPump = 1.25m, GramsPerSachet = 3m };

        Assert.Equal(expected, MedicationDoseConverter.IngredientMass(quantity, doseUnit, ingredient, formulation));
    }

    [Theory]
    [InlineData(Pumps, Gram)]
    [InlineData(Pumps, Ml)]
    [InlineData(Sachet, Gram)]
    public void IngredientMass_MissingRequiredPackageQuantity_ReturnsNull(
        MedicationDoseUnit doseUnit, MedicationDoseUnit ingredientUnit)
    {
        var ingredient = new ActiveIngredient("Test ingredient", null, 5m, ingredientUnit);
        var formulation = new CompoundInfo { ContainerVolumeMl = 12m, ContainerWeightGrams = 15m };

        Assert.Null(MedicationDoseConverter.IngredientMass(1m, doseUnit, ingredient, formulation));
    }
}
