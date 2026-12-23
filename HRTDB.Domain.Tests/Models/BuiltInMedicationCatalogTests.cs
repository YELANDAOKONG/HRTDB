using System.Globalization;

using HRTDB.Catalog;
using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Domain.Tests.Models;

public sealed class BuiltInMedicationCatalogTests
{
    [Fact]
    public void Search_BrandAliasAndSubstanceCode_ReturnMatchingStrengths()
    {
        var byBrand = BuiltInMedicationCatalog.Search(" PROGYNOVA ")
            .Where(preset => preset.Route == RouteOfAdministration.Oral).ToArray();
        var byAlias = BuiltInMedicationCatalog.Search("补佳乐");

        Assert.Equal(byBrand, byAlias.ToArray());
        var ukStrengths = byBrand.Where(preset => preset.LabelMarket == "GB")
            .Select(preset => Assert.Single(preset.Formulation.Ingredients).Strength);
        Assert.Equal(new[] { 1m, 2m }, ukStrengths);
        Assert.Contains(Find("progynon-depot-10-mg-per-ml"), BuiltInMedicationCatalog.Search(" ev "));
        Assert.Empty(BuiltInMedicationCatalog.Search("nonexistent-product"));
        Assert.Null(BuiltInMedicationCatalog.Find("Progynova"));
        Assert.Contains(Find(" PROGYNOVA-1-MG "), byBrand);
    }

    [Theory]
    [InlineData("德补", "DE", "progynova-de-1-mg", "progynova-de-2-mg")]
    [InlineData("德補", "DE", "progynova-de-1-mg", "progynova-de-2-mg")]
    [InlineData("泰补", "TH", "progynova-th-2-mg")]
    [InlineData("国补", "CN", "progynova-cn-1-mg")]
    public void Search_ProgynovaRegionalAlias_FindsOnlyTheMatchingPacks(string alias, string market, params string[] codes)
    {
        var results = BuiltInMedicationCatalog.Search(alias);

        Assert.Equal(codes, results.Select(preset => preset.Code));
        Assert.All(results, preset => Assert.Equal(market, preset.LabelMarket));
    }

    [Fact]
    public void CreateMedication_ProgynovaRegionalPacks_PreservesTheSelectionWithoutChangingTabletStrength()
    {
        var profileId = Guid.NewGuid();
        var german = Find("progynova-de-2-mg").CreateMedication(profileId);
        var thai = Find("progynova-th-2-mg").CreateMedication(profileId);

        Assert.NotEqual(german.BrandName, thai.BrandName);
        Assert.NotEqual(german.CompoundInfo!.Notes, thai.CompoundInfo!.Notes);
        Assert.Equal(Assert.Single(german.CompoundInfo.Ingredients), Assert.Single(thai.CompoundInfo.Ingredients));
        var snapshot = DoseSnapshot.Capture(thai, 1m, MedicationDoseUnit.Tablet);
        Assert.Equal(2m, Assert.Single(snapshot.Ingredients).CompoundMassMg);
    }

    [Fact]
    public void CreateMedication_WhenEdited_DoesNotChangeThePresetOrAnotherRecord()
    {
        var preset = Find("oestrogel-pump-0-06-percent");
        var firstProfileId = Guid.NewGuid();
        var secondProfileId = Guid.NewGuid();
        var first = preset.CreateMedication(firstProfileId);
        var second = preset.CreateMedication(secondProfileId);

        first.BrandName = "Edited brand";
        first.CommonRoutes.Clear();
        first.CompoundInfo = first.CompoundInfo! with { GramsPerPump = 2m };

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(firstProfileId, first.ProfileId);
        Assert.Equal(secondProfileId, second.ProfileId);
        Assert.Equal("Oestrogel", second.BrandName);
        Assert.Equal(RouteOfAdministration.TransdermalGel, Assert.Single(second.CommonRoutes));
        Assert.Equal(1.25m, second.CompoundInfo!.GramsPerPump);
        Assert.Equal(1.25m, preset.Formulation.GramsPerPump);
    }

    [Theory]
    [InlineData("oestrogel-pump-0-06-percent", MedicationDoseUnit.Pumps, "0.75")]
    [InlineData("androgel-sachet-40-5-mg", MedicationDoseUnit.Sachet, "40.5")]
    [InlineData("delestrogen-20-mg-per-ml", MedicationDoseUnit.Ml, "20")]
    [InlineData("zoladex-3-6-mg", MedicationDoseUnit.Implant, "3.6")]
    [InlineData("sandrena-sachet-0-5-mg", MedicationDoseUnit.Sachet, "0.5")]
    [InlineData("estreva-pump-0-1-percent", MedicationDoseUnit.Pumps, "0.5")]
    [InlineData("trelstar-11-25-mg", MedicationDoseUnit.Vial, "11.25")]
    [InlineData("lupron-depot-3-75-mg", MedicationDoseUnit.Syringe, "3.75")]
    [InlineData("andriol-testocaps-40-mg", MedicationDoseUnit.Capsule, "40")]
    [InlineData("primolut-n-5-mg", MedicationDoseUnit.Tablet, "5")]
    [InlineData("proscar-5-mg", MedicationDoseUnit.Tablet, "5")]
    public void CreateMedication_WithOnePreparationUnit_CapturesNominalIngredientMass(
        string code, MedicationDoseUnit unit, string expectedMass)
    {
        var snapshot = DoseSnapshot.Capture(Find(code).CreateMedication(Guid.NewGuid()), 1m, unit);

        Assert.Equal(decimal.Parse(expectedMass, CultureInfo.InvariantCulture),
            Assert.Single(snapshot.Ingredients).CompoundMassMg);
    }

    [Fact]
    public void Search_WhenGelHasPumpAndTubeVariants_KeepsPackagingSeparate()
    {
        var results = BuiltInMedicationCatalog.Search("爱斯妥");
        var tube = Find("oestrogel-tube-0-06-percent-30-g");
        var pump = Find("oestrogel-pump-0-06-percent");

        Assert.Contains(tube, results);
        Assert.Contains(pump, results);
        Assert.Equal(30m, tube.Formulation.ContainerWeightGrams);
        Assert.Null(tube.Formulation.GramsPerPump);
        Assert.Equal(1.25m, pump.Formulation.GramsPerPump);
    }

    [Theory]
    [InlineData("climara-50-mcg-per-day", "US", "3.8", "50")]
    [InlineData("climara-60-mcg-per-day", "US", "4.55", "60")]
    [InlineData("estradot-37-5-mcg-per-day", "IE", "0.585", "37.5")]
    [InlineData("evorel-100-mcg-per-day", "GB", "6.2", "100")]
    [InlineData("estramon-25-mcg-per-day", "DE", "2", "25")]
    [InlineData("estramon-37-5-mcg-per-day", "DE", "3", "37.5")]
    [InlineData("estramon-50-mcg-per-day", "DE", "4", "50")]
    [InlineData("estramon-75-mcg-per-day", "DE", "6", "75")]
    [InlineData("estramon-100-mcg-per-day", "DE", "8", "100")]
    [InlineData("estrana-0-09-mg", "JP", "0.09", null)]
    [InlineData("estrana-0-18-mg", "JP", "0.18", null)]
    [InlineData("estrana-0-36-mg", "JP", "0.36", null)]
    [InlineData("estrana-0-72-mg", "JP", "0.72", null)]
    public void CreateMedication_ForPatches_KeepsContentAndReleaseRateSeparate(
        string code, string market, string contentMg, string? releaseMcgPerDay)
    {
        var preset = Find(code);
        var snapshot = DoseSnapshot.Capture(preset.CreateMedication(Guid.NewGuid()), 1m, MedicationDoseUnit.Patch);
        decimal? expectedRelease = releaseMcgPerDay is null
            ? null
            : decimal.Parse(releaseMcgPerDay, CultureInfo.InvariantCulture);

        Assert.Equal(market, preset.LabelMarket);
        Assert.Equal(RouteOfAdministration.TransdermalPatch, preset.Route);
        Assert.Equal(decimal.Parse(contentMg, CultureInfo.InvariantCulture), Assert.Single(snapshot.Ingredients).CompoundMassMg);
        Assert.Equal(expectedRelease, snapshot.PatchReleaseMcgPerDay);
    }

    [Theory]
    [InlineData("色谱龙")]
    [InlineData("色譜龍")]
    public void Search_ByAndrocurAlias_FindsTheTurkishHundredMilligramTablet(string alias)
    {
        var preset = Find("androcur-100-mg");
        var product = preset.CreateMedication(Guid.NewGuid());
        var snapshot = DoseSnapshot.Capture(product, 1m, MedicationDoseUnit.Tablet);

        Assert.Contains(preset, BuiltInMedicationCatalog.Search(alias));
        Assert.Equal("TR", preset.LabelMarket);
        Assert.Equal(RouteOfAdministration.Oral, Assert.Single(product.CommonRoutes));
        Assert.Equal("CPA", product.SubstanceCode);
        Assert.Equal(100m, Assert.Single(snapshot.Ingredients).CompoundMassMg);
    }

    [Theory]
    [InlineData("土色")]
    [InlineData("台色")]
    [InlineData("德色")]
    public void Search_RegionalAndrocurNames_ResolveToTheSameFiftyMilligramPreset(string alias) =>
        Assert.Contains(Find("androcur-50-mg"), BuiltInMedicationCatalog.Search(alias));

    [Theory]
    [InlineData("Norethindrone", "primolut-n-5-mg")]
    [InlineData("RALOX", "evista-60-mg")]
    [InlineData("Leuprolide", "lupron-depot-3-75-mg")]
    public void Search_BySubstanceAlias_FindsMatchingProducts(string alias, string code) =>
        Assert.Contains(Find(code), BuiltInMedicationCatalog.Search(alias));

    [Fact]
    public void Search_ProgynovaTs_UsesTheMatchingClimaraPresets()
    {
        var results = BuiltInMedicationCatalog.Search("Progynova TS");

        Assert.Equal(2, results.Length);
        Assert.Contains(Find("climara-50-mcg-per-day"), results);
        Assert.Contains(Find("climara-100-mcg-per-day"), results);
    }

    [Fact]
    public void CreateMedication_ForSequentialPacks_KeepsSingleAndCombinedTabletsSeparate()
    {
        var profileId = Guid.NewGuid();
        var white = Find("climen-white-2-mg").CreateMedication(profileId);
        var pinkPreset = Find("climen-pink-2-mg-1-mg");
        var pink = pinkPreset.CreateMedication(profileId);
        var snapshot = DoseSnapshot.Capture(pink, 1m, MedicationDoseUnit.Tablet);

        Assert.Equal("EV", Assert.Single(white.CompoundInfo!.Ingredients).SubstanceCode);
        Assert.Null(pink.SubstanceCode);
        Assert.Equal(new[] { ("EV", 2m), ("CPA", 1m) },
            snapshot.Ingredients.Select(ingredient => (ingredient.Code!, ingredient.CompoundMassMg!.Value)));
        Assert.Contains(pinkPreset, BuiltInMedicationCatalog.Search("CPA"));
        Assert.Equal(4, BuiltInMedicationCatalog.Search("芬吗通").Length);
    }

    private static MedicationPreset Find(string code) =>
        Assert.IsType<MedicationPreset>(BuiltInMedicationCatalog.Find(code));
}
