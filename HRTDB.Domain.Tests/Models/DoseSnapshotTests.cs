using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Domain.UnitConversion;
using static HRTDB.Domain.Enums.MedicationDoseUnit;

namespace HRTDB.Domain.Tests.Models;

public sealed class DoseSnapshotTests
{
    public static TheoryData<MedicationDoseUnit, decimal> EquivalentDirectDoses => new()
    {
        { Mg, 3.565m },
        { Mcg, 3565m },
    };

    [Theory]
    [MemberData(nameof(EquivalentDirectDoses))]
    public void Capture_DirectDoseWithoutFormulation_NormalizesMassAndCapturesProductMetadata(
        MedicationDoseUnit unit, decimal quantity)
    {
        var product = new Medication
        {
            GenericName = "Test ester",
            BrandName = "Test brand",
            SubstanceCode = "EV",
            DosageForm = "Test form",
            IsCompounded = true,
        };

        var snapshot = DoseSnapshot.Capture(product, quantity, unit);

        Assert.Equal(product.Id, snapshot.MedicationId);
        Assert.Equal("Test ester", snapshot.GenericName);
        Assert.Equal("Test brand", snapshot.BrandName);
        Assert.Equal("EV", snapshot.SubstanceCode);
        Assert.Equal("Test form", snapshot.DosageForm);
        Assert.True(snapshot.IsCompounded);
        Assert.Null(snapshot.Formulation);
        Assert.Equal(quantity, snapshot.Quantity);
        Assert.Equal(unit, snapshot.Unit);
        Assert.Equal(new IngredientDose("Test ester", "EV", 3.565m, new HormoneMass("E2", 356.5m, 272.38m), 2.7238m),
            Assert.Single(snapshot.Ingredients));
    }

    [Fact]
    public void Capture_EmptyFormulationAndUnknownCode_PreservesDirectMassWithoutEquivalent()
    {
        var product = new Medication
        {
            GenericName = "Test substance", SubstanceCode = "unknown", CompoundInfo = new CompoundInfo(),
        };

        var snapshot = DoseSnapshot.Capture(product, 2.5m, Mg);

        Assert.Equal(new IngredientDose("Test substance", "unknown", 2.5m, null, null), Assert.Single(snapshot.Ingredients));
    }

    [Fact]
    public void Capture_DirectDoseWithOneIngredient_UsesReportedMassRatherThanLabelStrength()
    {
        var product = new Medication
        {
            GenericName = "Test product",
            SubstanceCode = "EV",
            CompoundInfo = new CompoundInfo { Ingredients = [new("Test parent", "E2", 50m, Tablet)] },
        };

        var ingredient = Assert.Single(DoseSnapshot.Capture(product, 250m, Mcg).Ingredients);

        Assert.Equal(new IngredientDose("Test parent", "E2", 0.25m, new HormoneMass("E2", 272.38m, 272.38m), 0.25m),
            ingredient);
    }

    [Fact]
    public void Capture_OneIngredientWithoutCode_FallsBackToProductCode()
    {
        var formulation = new CompoundInfo
        {
            GramsPerPump = 0.25m,
            Ingredients = [new("Test gel ingredient", null, 0.2m, Gram, IsPercent: true)],
        };
        var product = new Medication { SubstanceCode = "E2", CompoundInfo = formulation };

        var snapshot = DoseSnapshot.Capture(product, 3m, Pumps);

        Assert.Equal(formulation, snapshot.Formulation);
        Assert.Equal(new IngredientDose("Test gel ingredient", "E2", 1.5m, new HormoneMass("E2", 272.38m, 272.38m), 1.5m),
            Assert.Single(snapshot.Ingredients));
    }

    [Fact]
    public void Capture_MultipleIngredients_CalculatesEachIndependentlyWithoutProductCodeFallback()
    {
        var product = new Medication
        {
            SubstanceCode = "E2",
            CompoundInfo = new CompoundInfo
            {
                GramsPerSachet = 2m,
                Ingredients = [new("Known", "E2", 2m, Gram), new("Uncoded", null, 0.3m, Gram, IsPercent: true),
                    new("No matching basis", "P4", 1m, Ml)],
            },
        };

        var snapshot = DoseSnapshot.Capture(product, 1.5m, Sachet);

        Assert.Collection(snapshot.Ingredients,
            item => Assert.Equal(new IngredientDose("Known", "E2", 6m, new HormoneMass("E2", 272.38m, 272.38m), 6m), item),
            item => Assert.Equal(new IngredientDose("Uncoded", null, 9m, null, null), item),
            item => Assert.Equal(new IngredientDose("No matching basis", "P4", null, new HormoneMass("P4", 314.46m, 314.46m), null), item));
    }

    [Theory]
    [InlineData(Mg)]
    [InlineData(Mcg)]
    public void Capture_DirectMassWithMultipleIngredients_RejectsAmbiguousAllocation(MedicationDoseUnit unit)
    {
        var product = new Medication
        {
            CompoundInfo = new CompoundInfo { Ingredients = [new("First", null, 2m, Ml), new("Second", null, 3m, Ml)] },
        };

        Assert.Throws<ArgumentException>(() => DoseSnapshot.Capture(product, 1m, unit));
    }

    [Fact]
    public void Capture_PatchCount_UsesLoadedMassAndKeepsReleaseRateSeparate()
    {
        var product = new Medication
        {
            PatchReleaseMcgPerDay = 50m,
            CompoundInfo = new CompoundInfo { Ingredients = [new("Test patch ingredient", "E2", 1.25m, Patch)] },
        };

        var snapshot = DoseSnapshot.Capture(product, 1m, Patch);

        var ingredient = Assert.Single(snapshot.Ingredients);
        Assert.Equal(1.25m, ingredient.CompoundMassMg);
        Assert.Equal(1.25m, ingredient.ActiveEquivalentMg);
        Assert.Equal(50m, snapshot.PatchReleaseMcgPerDay);
    }

    [Fact]
    public void Capture_PatchReleaseRateWithoutLabelMass_DoesNotInferLoadedMass()
    {
        var product = new Medication { SubstanceCode = "E2", PatchReleaseMcgPerDay = 50m };

        var snapshot = DoseSnapshot.Capture(product, 1m, Patch);

        var ingredient = Assert.Single(snapshot.Ingredients);
        Assert.Null(ingredient.CompoundMassMg);
        Assert.Null(ingredient.ActiveEquivalentMg);
        Assert.Equal(50m, snapshot.PatchReleaseMcgPerDay);
    }

    [Fact]
    public void Capture_InvalidFormulation_RejectsEvenAnUnknownDose()
    {
        var product = new Medication { CompoundInfo = new CompoundInfo { MlPerPump = 0m } };

        Assert.Throws<ArgumentException>(() => DoseSnapshot.Capture(product, null, null));
    }

    [Theory]
    [InlineData(null, Mg)]
    [InlineData(1, null)]
    [InlineData(0, Mg)]
    [InlineData(-1, Mg)]
    public void WithDose_MissingHalfOrNonPositiveQuantity_RejectsDose(int? quantity, MedicationDoseUnit? unit)
    {
        var snapshot = DoseSnapshot.Capture(new Medication(), null, null);

        Assert.Throws<ArgumentException>(() => snapshot.WithDose(quantity, unit));
    }

    [Fact]
    public void WithDose_ClearingDose_KeepsIngredientAndConversionButRemovesMasses()
    {
        var snapshot = DoseSnapshot.Capture(new Medication { GenericName = "Test parent", SubstanceCode = "E2" }, 1m, Mg);

        var corrected = snapshot.WithDose(null, null);

        Assert.Null(corrected.Quantity);
        Assert.Null(corrected.Unit);
        Assert.Equal(new IngredientDose("Test parent", "E2", null, new HormoneMass("E2", 272.38m, 272.38m), null),
            Assert.Single(corrected.Ingredients));
        Assert.Equal(1m, Assert.Single(snapshot.Ingredients).CompoundMassMg);
    }

    [Fact]
    public void WithDose_RecordedConversionDiffersFromCatalog_UsesRecordedRatioWithoutChangingOriginal()
    {
        var savedConversion = new HormoneMass("E2", 400m, 200m);
        var snapshot = DoseSnapshot.Capture(new Medication { GenericName = "Test ester", SubstanceCode = "EV" }, null, null)
            with { Ingredients = [new("Test ester", "EV", null, savedConversion, null)] };

        var corrected = snapshot.WithDose(1250m, Mcg);

        Assert.Equal(new IngredientDose("Test ester", "EV", 1.25m, savedConversion, 0.625m),
            Assert.Single(corrected.Ingredients));
        Assert.Null(snapshot.Quantity);
        Assert.Null(Assert.Single(snapshot.Ingredients).CompoundMassMg);
    }
}
