using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using static HRTDB.Domain.Enums.MedicationDoseUnit;

namespace HRTDB.Domain.Tests.Models;

public sealed class ActiveIngredientTests
{
    public static TheoryData<MedicationDoseUnit, decimal, bool, decimal> Strengths => new()
    {
        { Tablet, 0.125m, false, 0.125m },
        { Ml, 0.06m, false, 0.06m },
        { Ml, 0.06m, true, 0.6m },
        { Gram, 2.75m, true, 27.5m },
        { Gram, 100m, true, 1000m },
    };

    [Theory]
    [MemberData(nameof(Strengths))]
    public void MilligramsPerUnit_LabelStrength_ConvertsPercentAndPreservesMassStrength(
        MedicationDoseUnit unit, decimal strength, bool isPercent, decimal expected)
    {
        var ingredient = new ActiveIngredient("Test ingredient", null, strength, unit, isPercent);

        Assert.Equal(expected, ingredient.MilligramsPerUnit());
    }
}
