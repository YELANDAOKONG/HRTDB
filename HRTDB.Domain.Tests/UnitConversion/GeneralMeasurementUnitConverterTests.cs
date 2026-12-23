using HRTDB.Domain.Enums;
using HRTDB.Domain.UnitConversion;
using static HRTDB.Domain.Enums.GeneralMeasurementUnit;

namespace HRTDB.Domain.Tests.UnitConversion;

public sealed class GeneralMeasurementUnitConverterTests
{
    public static TheoryData<GeneralMeasurementUnit, GeneralMeasurementUnit, decimal, decimal> KnownConversions => new()
    {
        { Mmhg, KPa, 760m, 101.325m },
        { KPa, Mmhg, 101.325m, 760m },
        { Mmhg, KPa, 120m, 15.9986842105m },
        { KPa, Mmhg, 0m, 0m },
        { Celsius, Fahrenheit, 0m, 32m },
        { Celsius, Fahrenheit, -40m, -40m },
        { Celsius, Fahrenheit, 37.5m, 99.5m },
        { Fahrenheit, Celsius, 32m, 0m },
        { Fahrenheit, Celsius, -4m, -20m },
        { Fahrenheit, Celsius, 98.6m, 37m },
        { MmolPerL, MgPerDl, 5.5m, 99.0858m },
        { MgPerDl, MmolPerL, 99.0858m, 5.5m },
        { MmolPerL, MgPerDl, 0m, 0m },
    };

    public static IEnumerable<object[]> DifferentUnitPairs =>
        from source in Enum.GetValues<GeneralMeasurementUnit>()
        from target in Enum.GetValues<GeneralMeasurementUnit>()
        where source != target
        select new object[] { source, target };

    [Theory]
    [MemberData(nameof(KnownConversions))]
    public void Convert_KnownValues_ReturnsExpectedResult(
        GeneralMeasurementUnit from, GeneralMeasurementUnit to, decimal value, decimal expected)
    {
        var actual = GeneralMeasurementUnitConverter.Convert(value, from, to);

        const int DecimalPlaces = 10;
        Assert.Equal(expected, actual, DecimalPlaces);
    }

    [Theory]
    [InlineData(Mmhg)]
    [InlineData(KPa)]
    [InlineData(Celsius)]
    [InlineData(Fahrenheit)]
    [InlineData(BeatsPerMinute)]
    [InlineData(Percentage)]
    [InlineData(MmolPerL)]
    [InlineData(MgPerDl)]
    public void Convert_SameUnit_PreservesExactValue(GeneralMeasurementUnit unit)
    {
        const decimal Value = 12.345678901234567890123456789m;

        Assert.True(GeneralMeasurementUnitConverter.CanConvert(unit, unit));
        Assert.Equal(Value, GeneralMeasurementUnitConverter.Convert(Value, unit, unit));
    }

    [Theory]
    [MemberData(nameof(DifferentUnitPairs))]
    public void CanConvert_DifferentUnits_OnlyAcceptsMatchingFamilies(
        GeneralMeasurementUnit from, GeneralMeasurementUnit to)
    {
        var matchingFamilies = FamilyOf(from) == FamilyOf(to);

        Assert.Equal(matchingFamilies, GeneralMeasurementUnitConverter.CanConvert(from, to));
        if (!matchingFamilies)
        {
            Assert.Throws<InvalidOperationException>(() => GeneralMeasurementUnitConverter.Convert(1m, from, to));
        }
    }

    [Theory]
    [InlineData((GeneralMeasurementUnit)(-1), Celsius)]
    [InlineData(Celsius, (GeneralMeasurementUnit)(-1))]
    public void Convert_UndefinedUnitInDifferentPair_RejectsConversion(
        GeneralMeasurementUnit from, GeneralMeasurementUnit to)
    {
        Assert.False(GeneralMeasurementUnitConverter.CanConvert(from, to));
        Assert.Throws<InvalidOperationException>(() => GeneralMeasurementUnitConverter.Convert(1m, from, to));
    }

    private static GeneralMeasurementUnit FamilyOf(GeneralMeasurementUnit unit) => unit switch
    {
        KPa => Mmhg,
        Fahrenheit => Celsius,
        MgPerDl => MmolPerL,
        _ => unit,
    };
}
