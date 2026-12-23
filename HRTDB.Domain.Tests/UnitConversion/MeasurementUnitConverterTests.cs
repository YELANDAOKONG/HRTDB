using HRTDB.Domain.Enums;
using HRTDB.Domain.UnitConversion;

namespace HRTDB.Domain.Tests.UnitConversion;

public sealed class MeasurementUnitConverterTests
{
    public static TheoryData<LengthUnit, LengthUnit, decimal, decimal> LengthConversions => new()
    {
        { LengthUnit.Inch, LengthUnit.Centimeter, 12.5m, 31.75m },
        { LengthUnit.Centimeter, LengthUnit.Inch, 31.75m, 12.5m },
        { LengthUnit.Inch, LengthUnit.Centimeter, 0m, 0m },
        { LengthUnit.Centimeter, LengthUnit.Inch, -2.54m, -1m },
    };

    public static TheoryData<MassUnit, MassUnit, decimal, decimal> MassConversions => new()
    {
        { MassUnit.Kilogram, MassUnit.Pound, 2.5m, 5.51155655462195m },
        { MassUnit.Pound, MassUnit.Kilogram, 5.51155655462195m, 2.5m },
        { MassUnit.Kilogram, MassUnit.Pound, -1m, -2.20462262184878m },
        { MassUnit.Pound, MassUnit.Kilogram, 0m, 0m },
    };

    [Theory]
    [MemberData(nameof(LengthConversions))]
    public void ConvertLength_KnownValues_ReturnsExpectedResult(
        LengthUnit from, LengthUnit to, decimal value, decimal expected)
    {
        Assert.Equal(expected, MeasurementUnitConverter.ConvertLength(value, from, to));
    }

    [Theory]
    [MemberData(nameof(MassConversions))]
    public void ConvertMass_KnownValues_ReturnsExpectedResult(
        MassUnit from, MassUnit to, decimal value, decimal expected)
    {
        Assert.Equal(expected, MeasurementUnitConverter.ConvertMass(value, from, to));
    }

    [Theory]
    [InlineData(LengthUnit.Centimeter)]
    [InlineData(LengthUnit.Inch)]
    public void ConvertLength_SameUnit_PreservesExactValue(LengthUnit unit)
    {
        Assert.Equal(decimal.MaxValue, MeasurementUnitConverter.ConvertLength(decimal.MaxValue, unit, unit));
    }

    [Theory]
    [InlineData(MassUnit.Kilogram)]
    [InlineData(MassUnit.Pound)]
    public void ConvertMass_SameUnit_PreservesExactValue(MassUnit unit)
    {
        Assert.Equal(decimal.MaxValue, MeasurementUnitConverter.ConvertMass(decimal.MaxValue, unit, unit));
    }

    [Theory]
    [InlineData((LengthUnit)(-1), LengthUnit.Centimeter)]
    [InlineData(LengthUnit.Inch, (LengthUnit)(-1))]
    public void ConvertLength_UndefinedUnitInDifferentPair_RejectsConversion(LengthUnit from, LengthUnit to)
    {
        Assert.Throws<InvalidOperationException>(() => MeasurementUnitConverter.ConvertLength(1m, from, to));
    }

    [Theory]
    [InlineData((MassUnit)(-1), MassUnit.Kilogram)]
    [InlineData(MassUnit.Pound, (MassUnit)(-1))]
    public void ConvertMass_UndefinedUnitInDifferentPair_RejectsConversion(MassUnit from, MassUnit to)
    {
        Assert.Throws<InvalidOperationException>(() => MeasurementUnitConverter.ConvertMass(1m, from, to));
    }
}
