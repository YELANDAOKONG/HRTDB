using HRTDB.Domain.Enums;
using HRTDB.Domain.UnitConversion;
using static HRTDB.Domain.Enums.LabUnit;

namespace HRTDB.Domain.Tests.UnitConversion;

public sealed class LabUnitConverterTests
{
    public static IEnumerable<object[]> UnitPairs =>
        from source in Enum.GetValues<LabUnit>()
        from target in Enum.GetValues<LabUnit>()
        select new object[] { source, target };

    public static TheoryData<LabUnit, LabUnit, decimal, decimal, decimal> MolecularConversions => new()
    {
        { PgPerMl, PmolPerL, 272.38m, LabUnitConverter.MolecularWeights.Estradiol, 1000m },
        { PmolPerL, PgPerMl, 1000m, LabUnitConverter.MolecularWeights.Estradiol, 272.38m },
        { NgPerDl, NmolPerL, 28.842m, LabUnitConverter.MolecularWeights.Testosterone, 1m },
        { NmolPerL, NgPerDl, 1m, LabUnitConverter.MolecularWeights.Testosterone, 28.842m },
        { MgPerDl, MmolPerL, 90.078m, 180.156m, 5m },
        { MmolPerL, MgPerDl, 0m, 180.156m, 0m },
        { PgPerMl, PmolPerL, -37.5m, 250m, -150m },
    };

    public static TheoryData<LabUnit, LabUnit, decimal, decimal, decimal> ActivityConversions => new()
    {
        { NgPerMl, MiuPerL, 1m, LabUnitConverter.ClinicalIuFactors.Prolactin, 21.2m },
        { MiuPerL, NgPerMl, 21.2m, LabUnitConverter.ClinicalIuFactors.Prolactin, 1m },
        { MgPerDl, IuPerMl, 1.25m, 2000m, 0.025m },
        { IuPerMl, MgPerDl, 0.025m, 2000m, 1.25m },
        { IuPerL, GPerL, 0m, 2000m, 0m },
        { GPerL, IuPerL, -0.25m, 2000m, -500m },
    };

    public static TheoryData<string, decimal, decimal> NamedMolecularWeights => new()
    {
        { nameof(LabUnitConverter.MolecularWeights.Estradiol), LabUnitConverter.MolecularWeights.Estradiol, 272.38m },
        { nameof(LabUnitConverter.MolecularWeights.Estrone), LabUnitConverter.MolecularWeights.Estrone, 270.37m },
        { nameof(LabUnitConverter.MolecularWeights.Estriol), LabUnitConverter.MolecularWeights.Estriol, 288.38m },
        { nameof(LabUnitConverter.MolecularWeights.Testosterone), LabUnitConverter.MolecularWeights.Testosterone, 288.42m },
        { nameof(LabUnitConverter.MolecularWeights.Dht), LabUnitConverter.MolecularWeights.Dht, 290.44m },
        { nameof(LabUnitConverter.MolecularWeights.Dhea), LabUnitConverter.MolecularWeights.Dhea, 288.42m },
        { nameof(LabUnitConverter.MolecularWeights.DheaS), LabUnitConverter.MolecularWeights.DheaS, 368.50m },
        { nameof(LabUnitConverter.MolecularWeights.Progesterone), LabUnitConverter.MolecularWeights.Progesterone, 314.46m },
        { nameof(LabUnitConverter.MolecularWeights.Cortisol), LabUnitConverter.MolecularWeights.Cortisol, 362.46m },
        { nameof(LabUnitConverter.MolecularWeights.Aldosterone), LabUnitConverter.MolecularWeights.Aldosterone, 360.44m },
    };

    [Theory]
    [MemberData(nameof(UnitPairs))]
    public void DirectConversion_UnitPair_MatchesExpectedCompatibilityAndScale(LabUnit from, LabUnit to)
    {
        const decimal Value = 2.5m;
        const decimal MolecularWeight = 250m;
        const decimal ActivityFactor = 2000m;
        var (sourceReference, sourceUnits) = ReferenceScale(from);
        var (targetReference, targetUnits) = ReferenceScale(to);
        var canConvert = sourceReference == targetReference;

        Assert.Equal(canConvert, LabUnitConverter.CanConvertDirect(from, to));
        if (!canConvert)
        {
            Assert.Throws<InvalidOperationException>(() => LabUnitConverter.Convert(Value, from, to));
            return;
        }

        var expected = Value * (targetUnits / sourceUnits);
        Assert.Equal(expected, LabUnitConverter.Convert(Value, from, to));
        Assert.Equal(expected, LabUnitConverter.Convert(Value, from, to, MolecularWeight));
        Assert.Equal(expected, LabUnitConverter.ConvertMassAndIu(Value, from, to, ActivityFactor));
    }

    [Theory]
    [InlineData(NgPerMl)]
    [InlineData(NmolPerL)]
    [InlineData(IuPerL)]
    [InlineData(Percentage)]
    [InlineData(NumberPerMicroL)]
    [InlineData(UPerL)]
    [InlineData(MEqPerL)]
    public void Convert_SameUnit_PreservesValueWithoutUsingAFactor(LabUnit unit)
    {
        const decimal Value = decimal.MaxValue;

        Assert.Equal(Value, LabUnitConverter.Convert(Value, unit, unit));
        Assert.Equal(Value, LabUnitConverter.Convert(Value, unit, unit, molecularWeightGPerMol: 0m));
        Assert.Equal(Value, LabUnitConverter.ConvertMassAndIu(Value, unit, unit, iuPerG: 0m));
    }

    [Theory]
    [MemberData(nameof(MolecularConversions))]
    public void Convert_MassAndMolarUnits_UsesMolecularWeight(
        LabUnit from, LabUnit to, decimal value, decimal molecularWeight, decimal expected)
    {
        Assert.Equal(expected, LabUnitConverter.Convert(value, from, to, molecularWeight));
    }

    [Theory]
    [MemberData(nameof(ActivityConversions))]
    public void ConvertMassAndIu_MassAndActivityUnits_UsesSpecificActivity(
        LabUnit from, LabUnit to, decimal value, decimal activityFactor, decimal expected)
    {
        Assert.Equal(expected, LabUnitConverter.ConvertMassAndIu(value, from, to, activityFactor));
    }

    [Theory]
    [MemberData(nameof(NamedMolecularWeights))]
    public void Convert_NamedAnalyte_ReturnsExpectedMassForOneNanomolePerLitre(
        string analyte, decimal molecularWeight, decimal expected)
    {
        var actual = LabUnitConverter.Convert(1m, NmolPerL, NgPerL, molecularWeight);

        Assert.True(expected == actual, $"{analyte}: expected {expected} ng/L, got {actual} ng/L.");
    }

    [Theory]
    [InlineData(PgPerMl, PmolPerL, 0)]
    [InlineData(PmolPerL, PgPerMl, -1)]
    public void Convert_NonPositiveMolecularWeight_RejectsInput(LabUnit from, LabUnit to, int molecularWeight)
    {
        Assert.Throws<ArgumentOutOfRangeException>("molecularWeightGPerMol",
            () => LabUnitConverter.Convert(1m, from, to, molecularWeight));
    }

    [Theory]
    [InlineData(NgPerMl, MiuPerL, 0)]
    [InlineData(MiuPerL, NgPerMl, -1)]
    public void ConvertMassAndIu_NonPositiveActivityFactor_RejectsInput(LabUnit from, LabUnit to, int activityFactor)
    {
        Assert.Throws<ArgumentOutOfRangeException>("iuPerG",
            () => LabUnitConverter.ConvertMassAndIu(1m, from, to, activityFactor));
    }

    [Theory]
    [InlineData(NgPerMl, IuPerL)]
    [InlineData(IuPerL, NgPerMl)]
    [InlineData(IuPerL, NmolPerL)]
    [InlineData(NmolPerL, IuPerL)]
    [InlineData(Percentage, GPerL)]
    [InlineData(UPerL, IuPerL)]
    [InlineData(MEqPerL, NmolPerL)]
    public void Convert_MolecularWeightForUnsupportedDimensions_RejectsConversion(LabUnit from, LabUnit to)
    {
        Assert.Throws<InvalidOperationException>(() => LabUnitConverter.Convert(1m, from, to, 250m));
    }

    [Theory]
    [InlineData(NgPerMl, NmolPerL)]
    [InlineData(NmolPerL, NgPerMl)]
    [InlineData(IuPerL, NmolPerL)]
    [InlineData(NmolPerL, IuPerL)]
    [InlineData(NumberPerMicroL, GPerL)]
    [InlineData(IuPerL, UPerL)]
    [InlineData(MEqPerL, IuPerL)]
    public void ConvertMassAndIu_ActivityFactorForUnsupportedDimensions_RejectsConversion(LabUnit from, LabUnit to)
    {
        Assert.Throws<InvalidOperationException>(() => LabUnitConverter.ConvertMassAndIu(1m, from, to, 2000m));
    }

    [Theory]
    [InlineData((LabUnit)(-1), PgPerMl)]
    [InlineData(PgPerMl, (LabUnit)(-1))]
    public void Convert_UndefinedUnitInDifferentPair_RejectsInput(LabUnit from, LabUnit to)
    {
        Assert.Throws<ArgumentOutOfRangeException>("unit", () => LabUnitConverter.CanConvertDirect(from, to));
        Assert.Throws<ArgumentOutOfRangeException>("unit", () => LabUnitConverter.Convert(1m, from, to));
        Assert.Throws<ArgumentOutOfRangeException>("unit", () => LabUnitConverter.Convert(1m, from, to, 250m));
        Assert.Throws<ArgumentOutOfRangeException>("unit", () => LabUnitConverter.ConvertMassAndIu(1m, from, to, 2000m));
    }

    // Express the value of one reference unit in each target unit, rather than using the implementation's SI scales.
    private static (LabUnit Reference, decimal UnitsPerReference) ReferenceScale(LabUnit unit) => unit switch
    {
        UgPerMl => (NgPerMl, 0.001m),
        UgPerDl => (NgPerMl, 0.1m),
        UgPerL => (NgPerMl, 1m),
        NgPerDl => (NgPerMl, 100m),
        NgPerL or PgPerMl => (NgPerMl, 1000m),
        PgPerDl => (NgPerMl, 100_000m),
        PgPerL => (NgPerMl, 1_000_000m),
        GPerL => (NgPerMl, 0.000001m),
        GPerDl => (NgPerMl, 0.0000001m),
        MgPerDl => (NgPerMl, 0.0001m),
        NmolPerMl => (NmolPerL, 0.001m),
        NmolPerDl => (NmolPerL, 0.1m),
        PmolPerDl => (NmolPerL, 100m),
        PmolPerL => (NmolPerL, 1000m),
        MmolPerL => (NmolPerL, 0.000001m),
        IuPerMl => (MiuPerL, 0.000001m),
        MiuPerMl or IuPerL => (MiuPerL, 0.001m),
        MicroIuPerMl => (MiuPerL, 1m),
        _ => (unit, 1m),
    };
}
