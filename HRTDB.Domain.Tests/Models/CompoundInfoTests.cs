using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using static HRTDB.Domain.Enums.MedicationDoseUnit;

namespace HRTDB.Domain.Tests.Models;

public sealed class CompoundInfoTests
{
    [Fact]
    public void Validate_OmittedPackageQuantitiesAndIngredients_AcceptsUnspecifiedFormulation()
    {
        new CompoundInfo().Validate();
    }

    [Theory]
    [InlineData(nameof(CompoundInfo.GramsPerPump), 0)]
    [InlineData(nameof(CompoundInfo.MlPerPump), -1)]
    [InlineData(nameof(CompoundInfo.GramsPerSachet), 0)]
    [InlineData(nameof(CompoundInfo.ContainerVolumeMl), -1)]
    [InlineData(nameof(CompoundInfo.ContainerWeightGrams), 0)]
    public void Validate_NonPositivePackageQuantity_RejectsFormulation(string property, int value)
    {
        var formulation = property switch
        {
            nameof(CompoundInfo.GramsPerPump) => new CompoundInfo { GramsPerPump = value },
            nameof(CompoundInfo.MlPerPump) => new CompoundInfo { MlPerPump = value },
            nameof(CompoundInfo.GramsPerSachet) => new CompoundInfo { GramsPerSachet = value },
            nameof(CompoundInfo.ContainerVolumeMl) => new CompoundInfo { ContainerVolumeMl = value },
            nameof(CompoundInfo.ContainerWeightGrams) => new CompoundInfo { ContainerWeightGrams = value },
            _ => throw new ArgumentOutOfRangeException(nameof(property)),
        };

        Assert.Throws<ArgumentException>(formulation.Validate);
    }

    [Theory]
    [InlineData("", 1, Gram, false)]
    [InlineData(" \t", 1, Gram, false)]
    [InlineData("Ingredient", 0, Ml, false)]
    [InlineData("Ingredient", -1, Gram, true)]
    [InlineData("Ingredient", 1, Mg, false)]
    [InlineData("Ingredient", 1, Mcg, false)]
    [InlineData("Ingredient", 1, (MedicationDoseUnit)(-1), false)]
    [InlineData("Ingredient", 1, Tablet, true)]
    [InlineData("Ingredient", 1, Pumps, true)]
    public void Validate_InvalidIngredient_RejectsFormulation(
        string name, int strength, MedicationDoseUnit unit, bool isPercent)
    {
        var formulation = new CompoundInfo { Ingredients = [new(name, null, strength, unit, isPercent)] };

        Assert.Throws<ArgumentException>(formulation.Validate);
    }

    [Fact]
    public void Validate_ExactlyOneGramPerGram_AcceptsMixedStrengthsAndSeparateBases()
    {
        var formulation = new CompoundInfo
        {
            GramsPerPump = 0.25m,
            MlPerPump = 0.3m,
            GramsPerSachet = 0.5m,
            ContainerVolumeMl = 25m,
            ContainerWeightGrams = 20m,
            Ingredients =
            [
                new("Weight percent", null, 45m, Gram, IsPercent: true),
                new("Mass per gram", null, 550m, Gram),
                new("Volume percent", null, 1m, Ml, IsPercent: true),
                new("Mass per tablet", null, 50m, Tablet),
            ],
        };

        formulation.Validate();
    }

    [Fact]
    public void Validate_CombinedWeightJustAboveOneGramPerGram_RejectsFormulation()
    {
        var formulation = new CompoundInfo
        {
            Ingredients =
            [
                new("Weight percent", null, 99m, Gram, IsPercent: true),
                new("Mass per gram", null, 10.001m, Gram),
            ],
        };

        Assert.Throws<ArgumentException>(formulation.Validate);
    }
}
