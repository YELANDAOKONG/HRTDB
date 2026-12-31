using HRTDB.Catalog;
using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Domain.UnitConversion;
using HRTDB.Estimation.Calibration;
using HRTDB.Estimation.Core;
using HRTDB.Estimation.Diagnostics;
using HRTDB.Estimation.Parameters;

using static HRTDB.Domain.Enums.RouteOfAdministration;

namespace HRTDB.Domain.Tests.Estimation;

public sealed class EstimationTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly Guid _profileId = Guid.NewGuid();
    private readonly Guid _markerId = Guid.NewGuid();

    [Fact]
    public void Injection_RequiresAnExactRouteEvenWhenBothRoutesAreSupported()
    {
        var request = Request(EstimationTarget.Testosterone);
        var unknown = HormoneEstimator.Run(request, [Direct(UnspecifiedInjection, "TC", 100)]);
        var im = HormoneEstimator.Run(request, [Direct(IntramuscularInjection, "TC", 100)]);
        var sc = HormoneEstimator.Run(request, [Direct(SubcutaneousInjection, "TC", 100)]);

        Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, Assert.Single(unknown.DoseDiagnostics).Issue);
        Assert.Empty(im.DoseDiagnostics);
        Assert.Empty(sc.DoseDiagnostics);
        var at = Start.AddHours(24);
        Assert.NotEqual(im.At(at).Exogenous, sc.At(at).Exogenous);
    }

    [Theory]
    [InlineData(2, 3.6940092543282184)]
    [InlineData(24, 213.84458154377074)]
    [InlineData(48, 336.9190016731633)]
    [InlineData(168, 89.32787348080782)]
    [InlineData(336, 7.008846843092029)]
    public void DualDepot_EstradiolValerate_MatchesDistinctRootReference(int hour, double expected)
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var result = HormoneEstimator.Run(Request(), [dose]);

        Assert.Equal(LabUnit.PgPerMl, result.Unit);
        Assert.Equal(expected, result.At(Start.AddHours(hour)).Exogenous, 8);
        Assert.Null(result.At(Start.AddHours(hour)).Total);
        Assert.Empty(result.DoseDiagnostics);
    }

    [Theory]
    [InlineData("TC", 200, 72, 758)]
    [InlineData("TE", 250, 56, 1999.9668092964168)]
    [InlineData("TU", 500, 168, 1378.6476)]
    public void DualDepot_Testosterone_MatchesRecorderAnchorRegression(string code, int mg, int hour, double expected)
    {
        var result = HormoneEstimator.Run(Request(EstimationTarget.Testosterone), [Direct(IntramuscularInjection, code, mg)]);

        Assert.Equal(LabUnit.NgPerDl, result.Unit);
        Assert.Equal(expected, result.At(Start.AddHours(hour)).Exogenous, 7);
    }

    [Fact]
    public void SingleDepot_ChangesOnlyDepotShape_AndKeepsIndependentRouteCoverage()
    {
        var dose = Direct(IntramuscularInjection, "TC", 100);
        var request = Request(EstimationTarget.Testosterone);
        var dual = HormoneEstimator.Run(request, [dose]);
        var single = HormoneEstimator.Run(request with { Model = EstimationModel.SingleDepot }, [dose]);
        var at = Start.AddHours(72);

        Assert.Empty(single.DoseDiagnostics);
        Assert.InRange(single.At(at).Exogenous, 100, dual.At(at).Exogenous - 30);
        Assert.Equal(dual.ParameterSet, single.ParameterSet);
        Assert.NotEqual(dual.Request.Model, single.Request.Model);
    }

    [Fact]
    public void ParameterSets_RequireAKnownIdAndKeepTheDefaultCurve()
    {
        var request = Request();
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var defaultResult = HormoneEstimator.Run(request, [dose]);
        var explicitDefault = HormoneEstimator.Run(request with { ParameterSetId = "HRTDB" }, [dose]);

        Assert.Equal(defaultResult.At(Start.AddHours(48)), explicitDefault.At(Start.AddHours(48)));
        Assert.Equal(defaultResult.ParameterSet, explicitDefault.ParameterSet);
        Assert.Equal(explicitDefault.ParameterSet, Assert.Single(ParameterCatalog.AvailableSets, set => set.Id == "HRTDB"));
        Assert.Equal(6, ParameterCatalog.AvailableSets.Length);
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with { ParameterSetId = "Unknown" }, [dose]));
    }

    [Theory]
    [InlineData("Recorder", .062258288229969413)]
    [InlineData("Transmtf", .0623)]
    [InlineData("Kira", .078)]
    [InlineData("Oyama", .0623)]
    [InlineData("Featherline", .078)]
    public void ParameterSets_SameDepotFormula_UsesEachReviewedEstradiolValeratePrior(string id, double exposure)
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var result = HormoneEstimator.Run(Request() with { ParameterSetId = id }, [dose]);

        Assert.Equal(id, result.ParameterSet.Id);
        var applied = Assert.Single(result.AppliedParameters);
        Assert.Equal(dose.Id, applied.LogId);
        Assert.Equal(exposure, applied.Route.FastExposure);
        Assert.Equal(exposure, applied.Route.SlowExposure);
        foreach (var hour in new[] { 2, 24, 48, 168, 336 })
        {
            var shape = .4 * Chain(hour, .0216, .07, .041) + .6 * Chain(hour, .0138, .07, .041);
            Assert.Equal(5 * (272.38 / 356.5) * exposure * shape * 1e6 / 140, result.At(Start.AddHours(hour)).Exogenous, 8);
        }
    }

    [Fact]
    public void ParameterSets_SameOyamaPrior_SeparatesFormulaAndCalibration()
    {
        var dose = Direct(IntramuscularInjection, "TE", 100);
        var request = Request(EstimationTarget.Testosterone) with { ParameterSetId = "Oyama", Baseline = 10 };
        var dual = HormoneEstimator.Run(request, [dose]);
        var single = HormoneEstimator.Run(request with { Model = EstimationModel.SingleDepot }, [dose]);
        var recorder = HormoneEstimator.Run(request with { ParameterSetId = "Recorder" }, [dose]);
        var at = Start.AddHours(72);
        var report = Report(at, at.AddHours(1), (decimal)(10 + 1.4 * dual.At(at).Exogenous), LabUnit.NgPerDl);
        var calibrated = HormoneEstimator.Run(request with { Calibration = CalibrationMethod.Amplitude }, [dose], [report]);

        var prior = Assert.Single(dual.AppliedParameters).Route;
        var reduced = Assert.Single(single.AppliedParameters).Route;
        Assert.Equal(.4, prior.FastFraction);
        Assert.Equal(.2, prior.HydrolysisRate);
        Assert.Equal(.035, prior.EliminationRate);
        Assert.Equal(1, prior.LitersPerKg);
        Assert.Equal(1, reduced.FastFraction);
        Assert.Equal(1 / (.4 / .035 + .6 / .008), reduced.FastRate, 12);
        Assert.NotEqual(dual.At(at).Exogenous, single.At(at).Exogenous);
        Assert.NotEqual(dual.At(at).Exogenous, recorder.At(at).Exogenous);
        Assert.Equal(dual.ParameterSet, single.ParameterSet);
        Assert.Equal(dual.ParameterSet, calibrated.ParameterSet);
        Assert.Equal(dual.AppliedParameters[0], calibrated.AppliedParameters[0]);
        Assert.Equal(1.4, calibrated.Amplitude, 5);
    }

    [Fact]
    public void ParameterSets_KiraSublingual_UsesTheSelectedTierAndBothBranchRates()
    {
        var dose = Direct(Sublingual, "E2", 1);
        dose.Administration = new() { Sublingual = new(10) };
        var result = HormoneEstimator.Run(Request() with { ParameterSetId = "Kira" }, [dose]);
        var baseline = HormoneEstimator.Run(Request(), [dose]);

        var applied = Assert.Single(result.AppliedParameters).Route;
        Assert.Equal(.06, applied.FastFraction);
        Assert.Equal(1.2, applied.FastEliminationRate);
        Assert.Equal(.004, applied.SwallowedRecyclingExposure);
        Assert.All(new[] { result, baseline }, estimate =>
            Assert.Equal(DoseIssue.UncertainSublingualExposure, Assert.Single(estimate.DoseDiagnostics).Issue));
        foreach (var hour in new[] { 1, 3, 8, 24 })
        {
            var fast = .06 * Bateman(hour, 1.8, 1.2);
            var slow = (.94 * .03 + .004) * Bateman(hour, .045, .41);
            Assert.Equal((fast + slow) * 1e6 / 140, result.At(Start.AddHours(hour)).Exogenous, 8);
        }

        Assert.True(result.At(Start.AddHours(1)).Exogenous < baseline.At(Start.AddHours(1)).Exogenous);
        Assert.False(result.At(Start.AddHours(1)).HasIncompleteHistory);
    }

    [Fact]
    public void ParameterSets_Divigel_RequiresAnExactPreparationAndExplicitLayeredModel()
    {
        var product = Product("E2");
        product.BrandName = "Divigel";
        product.CompoundInfo = new() { Ingredients = [new("Estradiol", "E2", 1, MedicationDoseUnit.Gram)] };
        var dose = ProductDose(product, TransdermalGel, 1);
        dose.Administration = new() { Site = new(BodyRegion.Thigh) };
        dose.Administration = dose.Administration with { Gel = new(WashAfterHours: 2) };
        var request = Request() with { Model = EstimationModel.DualDepotWithLayeredGel, ParameterSetId = "Transmtf" };
        var estimate = HormoneEstimator.Run(request, [dose]);
        var alternateModel = HormoneEstimator.Run(request with { Model = EstimationModel.DualDepot }, [dose]);
        var defaultSet = HormoneEstimator.Run(request with { ParameterSetId = "HRTDB" }, [dose]);
        product.CompoundInfo = new() { Ingredients = [new("Estradiol", "E2", .6m, MedicationDoseUnit.Gram)] };
        var otherStrength = ProductDose(product, TransdermalGel, 1);
        otherStrength.Administration = new() { Site = new(BodyRegion.Thigh) };
        var mismatch = HormoneEstimator.Run(request, [otherStrength]);

        var applied = Assert.Single(estimate.AppliedParameters);
        var gel = Assert.IsType<AppliedGelParameters>(applied.Gel);
        Assert.Equal("Divigel", gel.Prior.BrandName);
        Assert.Equal(200, gel.AreaCm2);
        Assert.Equal(2, gel.WashAfterHours);
        Assert.Equal(.168, gel.PenetrationRate);
        Assert.Equal(.024, gel.ReservoirReleaseRate);
        var expected = .168 / 1.4 * Chain(1, 1.4, .024, .41) * 1e6 / 140;
        Assert.Equal(expected, estimate.At(Start.AddHours(1)).Exogenous, 8);
        Assert.Contains(estimate.DoseDiagnostics, diagnostic => diagnostic.Issue == DoseIssue.UncertainLayeredGelExposure);
        Assert.All(new[] { alternateModel, defaultSet, mismatch }, unsupported =>
        {
            Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, Assert.Single(unsupported.DoseDiagnostics).Issue);
            Assert.True(unsupported.At(Start.AddHours(1)).HasIncompleteHistory);
            Assert.Empty(unsupported.AppliedParameters);
        });
    }

    [Fact]
    public void ParameterSets_MissingRouteDoesNotBorrowDefaultsButExperimentalDepotStillRuns()
    {
        var estradiol = Direct(IntramuscularInjection, "EU", 20);
        var testosterone = Direct(IntramuscularInjection, "TC", 100);
        var unsupported = HormoneEstimator.Run(Request(EstimationTarget.Testosterone) with { ParameterSetId = "Kira", Baseline = 10 }, [testosterone]);
        var experiment = HormoneEstimator.Run(Request() with { ParameterSetId = "Transmtf" }, [estradiol]);

        Assert.Equal(DoseIssue.ExperimentalDepotPrior, Assert.Single(experiment.DoseDiagnostics).Issue);
        Assert.False(experiment.At(Start.AddDays(1)).HasIncompleteHistory);
        Assert.True(experiment.At(Start.AddDays(1)).Exogenous > 0);
        Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, Assert.Single(unsupported.DoseDiagnostics).Issue);
        Assert.Empty(unsupported.AppliedParameters);
        Assert.Null(unsupported.At(Start.AddDays(1)).Total);
        var invalidAdjustment = unsupported.Request with { RouteAdjustments = [new("TC", IntramuscularInjection, "Test")] };
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(invalidAdjustment, [testosterone]));
    }

    [Fact]
    public void ParameterSets_KiraCypionate_DoesNotSilentlyTreatAqueousSuspensionsAsOil()
    {
        var product = Product("EC");
        product.BrandName = "Test suspension";
        product.CompoundInfo = new() { Vehicle = VehicleType.Aqueous, Ingredients = [new("Estradiol cypionate", "EC", 5m, MedicationDoseUnit.Ml)] };
        var aqueous = ProductDose(product, IntramuscularInjection, 5);
        var oil = ProductDose(BuiltInMedicationCatalog.Find("depo-estradiol-5-mg-per-ml")!.CreateMedication(_profileId), IntramuscularInjection, 5);
        var untyped = Direct(IntramuscularInjection, "EC", 5);
        var request = Request() with { ParameterSetId = "Kira" };

        var unsupported = HormoneEstimator.Run(request, [aqueous]);
        var supported = HormoneEstimator.Run(request, [oil]);
        var assumption = HormoneEstimator.Run(request, [untyped]);

        Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, Assert.Single(unsupported.DoseDiagnostics).Issue);
        Assert.Empty(unsupported.AppliedParameters);
        Assert.Empty(supported.DoseDiagnostics);
        Assert.True(supported.At(Start.AddDays(2)).Exogenous > 0);
        Assert.Equal(DoseIssue.AssumedOilVehicle, Assert.Single(assumption.DoseDiagnostics).Issue);
        Assert.Equal(supported.At(Start.AddDays(2)), assumption.At(Start.AddDays(2)));

        product.CompoundInfo = product.CompoundInfo with { Vehicle = new("example.base"), Form = new("example.form") };
        var unknown = HormoneEstimator.Run(request, [ProductDose(product, IntramuscularInjection, 5)]);
        Assert.Equal(supported.At(Start.AddDays(2)), unknown.At(Start.AddDays(2)));
        Assert.Contains(unknown.DoseDiagnostics, d => d.Issue == DoseIssue.UnrecognizedVehicle);
        Assert.Contains(unknown.DoseDiagnostics, d => d.Issue == DoseIssue.UnrecognizedPreparationForm);
    }

    [Fact]
    public void ParameterSets_OyamaTestosteroneGel_MatchesAndroGelOnePercentOnly()
    {
        var product = Product("T");
        product.BrandName = "AndroGel";
        product.CompoundInfo = new() { Ingredients = [new("Testosterone", "T", 10, MedicationDoseUnit.Gram)] };
        var onePercent = ProductDose(product, TransdermalGel, 50);
        onePercent.Administration = new() { Site = new(BodyRegion.Arm) };
        var otherProduct = BuiltInMedicationCatalog.Find("androgel-pump-1-62-percent")!.CreateMedication(_profileId);
        var otherStrength = ProductDose(otherProduct, TransdermalGel, 40.5m);
        otherStrength.Administration = new() { Site = new(BodyRegion.Arm) };
        var request = Request(EstimationTarget.Testosterone) with { ParameterSetId = "Oyama" };

        var estimate = HormoneEstimator.Run(request, [onePercent]);
        var mismatch = HormoneEstimator.Run(request, [otherStrength]);

        Assert.Equal(10m, Assert.Single(estimate.AppliedParameters).Route.StrengthMg);
        Assert.Equal(50 * .1 * Bateman(4, .05, .5) * 1e5 / 70, estimate.At(Start.AddHours(4)).Exogenous, 8);
        Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, Assert.Single(mismatch.DoseDiagnostics).Issue);
        Assert.Empty(mismatch.AppliedParameters);
    }

    [Fact]
    public void Patch_BrandAloneCannotSupplyRateOrLoad()
    {
        var product = Product("T");
        product.BrandName = "Androderm";
        var patch = Patch(product, Start);
        var result = HormoneEstimator.Run(Request(EstimationTarget.Testosterone) with { ParameterSetId = "Recorder" }, [patch]);

        Assert.Equal(DoseIssue.MissingReleaseRate, Assert.Single(result.DoseDiagnostics).Issue);
        Assert.Empty(result.AppliedParameters);
    }

    [Fact]
    public void ParameterSets_RecorderOralValerateUsesTheDispatchedBatemanKernel()
    {
        var dose = Direct(Oral, "EV", 2);
        var original = HormoneEstimator.Run(Request(), [dose]);
        var recorder = HormoneEstimator.Run(Request() with { ParameterSetId = "Recorder" }, [dose]);
        var at = Start.AddHours(4);

        Assert.Equal(0, Assert.Single(recorder.AppliedParameters).Route.HydrolysisRate);
        Assert.Equal(.07, Assert.Single(original.AppliedParameters).Route.HydrolysisRate);
        Assert.Equal(2 * (272.38 / 356.5) * .03 * Bateman(4, .05, .41) * 1e6 / 140, recorder.At(at).Exogenous, 8);
        Assert.NotEqual(recorder.At(at).Exogenous, original.At(at).Exogenous);
    }

    [Fact]
    public void RouteAdjustments_ApplyOnlyToMatchingDosesAndDoNotChangeTheCatalog()
    {
        var injectable = Direct(IntramuscularInjection, "EV", 5);
        var oral = Direct(Oral, "EV", 2);
        var request = Request();
        var epoch = Start.AddHours(4);
        var original = HormoneEstimator.Run(request, [injectable, oral]);
        var injectionContribution = HormoneEstimator.Run(request, [injectable]).At(epoch).Exogenous;
        var adjustment = new RouteAdjustment("EV", IntramuscularInjection, "Synthetic sensitivity test")
        {
            ExposureMultiplier = 2
        };

        var adjusted = HormoneEstimator.Run(request with { RouteAdjustments = [adjustment] }, [injectable, oral]);

        Assert.Equal(original.At(epoch).Exogenous + injectionContribution, adjusted.At(epoch).Exogenous, 8);
        Assert.Equal(adjustment, Assert.Single(adjusted.Request.RouteAdjustments));
        var applied = Assert.Single(adjusted.AppliedParameters, entry => entry.LogId == injectable.Id);
        Assert.Equal(adjustment.Source, applied.AdjustmentSource);
        Assert.Equal(2, applied.ExposureMultiplier);
        Assert.Equal(original.At(epoch), HormoneEstimator.Run(request, [injectable, oral]).At(epoch));
    }

    [Fact]
    public void RouteAdjustments_ThreeCoincidentRates_MatchTheAnalyticalLimit()
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        const double rate = .041;
        const double hours = 48;
        var adjustment = new RouteAdjustment("EV", IntramuscularInjection, "Coincident-rate reference")
        {
            FastFraction = 1,
            AbsorptionRateMultiplier = rate / .0216,
            HydrolysisRateMultiplier = rate / .07,
        };
        var expected = 5 * (272.38 / 356.5) * .062258288229969413 * Math.Pow(rate * hours, 2) / 2
            * Math.Exp(-rate * hours) * 1e6 / 140;

        var result = HormoneEstimator.Run(Request() with { RouteAdjustments = [adjustment] }, [dose]);

        Assert.Equal(expected, result.At(Start.AddHours(hours)).Exogenous, 8);
    }

    [Fact]
    public void RouteAdjustments_RejectUnsupportedFieldsAndDuplicateKeys()
    {
        var request = Request();
        var patch = new RouteAdjustment("E2", TransdermalPatch, "Synthetic sensitivity test");
        var depot = new RouteAdjustment("EV", IntramuscularInjection, "Synthetic sensitivity test");

        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with
            { RouteAdjustments = [patch with { HydrolysisRateMultiplier = 2 }] }, []));
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with
            { RouteAdjustments = [depot with { FastFraction = double.NaN }] }, []));
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with
            { RouteAdjustments = [depot, depot with { CompoundCode = " ev " }] }, []));
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with
            { RouteAdjustments = [depot with { Route = UnspecifiedInjection }] }, []));
    }

    [Fact]
    public void Estimate_UsesOriginalDoseSnapshot_AndDoesNotRetainMutableRecords()
    {
        var product = Product("E2");
        var log = ProductDose(product, Oral, 1);
        product.SubstanceCode = "T";
        log.Dose = 1000;
        var result = HormoneEstimator.Run(Request(), [log]);
        log.Date = log.Date.AddDays(2);

        const double hours = 2;
        var amount = .03 * .32 * (Math.Exp(-.32 * hours) - Math.Exp(-.41 * hours)) / (.41 - .32);
        Assert.Equal(amount * 1e6 / 140, result.At(Start.AddHours(hours)).Exogenous, 8);
    }

    [Fact]
    public void Patch_UsesItsLinkedRemoval_NotAnotherPatchRemovalOrLoadedMass()
    {
        var product = Product("E2");
        product.PatchReleaseMcgPerDay = 100;
        var a = Patch(product, Start);
        var b = Patch(product, Start.AddHours(4));
        var endA = Removal(a, Start.AddHours(12));
        var endB = Removal(b, Start.AddHours(24));
        var result = HormoneEstimator.Run(Request(), [b, endA, a, endB]);

        var expected = 100d / 24_000 / .41 * 1e6 / 140 *
            ((1 - Math.Exp(-.41 * 12)) * Math.Exp(-.41 * 4) + (1 - Math.Exp(-.41 * 12)));
        Assert.Equal(expected, result.At(Start.AddHours(16)).Exogenous, 8);
        Assert.Empty(result.DoseDiagnostics);
        var applied = Assert.Single(result.AppliedParameters, entry => entry.LogId == a.Id);
        Assert.Equal(100d / 24_000, applied.PatchInputMgPerHour);
        Assert.Equal(12, applied.PatchWearHours);
        Assert.Null(applied.ActiveMassMg);
    }

    [Theory]
    [InlineData("HRTDB", .0035)]
    [InlineData("Kira", .0035)]
    [InlineData("Featherline", .0035)]
    [InlineData("Recorder", .0075)]
    [InlineData("Transmtf", .0075)]
    [InlineData("Oyama", .0075)]
    public void Patch_EstranaUsesSnapshotLoadUntilRemoval(string set, double rate)
    {
        var product = BuiltInMedicationCatalog.Find("estrana-0-72-mg")!.CreateMedication(_profileId);
        var patch = Patch(product, Start);
        product.PatchReleaseMcgPerDay = 100;
        var result = HormoneEstimator.Run(Request() with { ParameterSetId = set }, [patch, Removal(patch, Start.AddHours(48))]);

        Assert.Equal(DoseIssue.PatchLoadUsed, Assert.Single(result.DoseDiagnostics).Issue);
        var applied = Assert.Single(result.AppliedParameters);
        Assert.Equal(.72, applied.ActiveMassMg);
        Assert.Null(applied.PatchInputMgPerHour);
        Assert.Equal(rate, applied.Route.FastRate);
        Assert.Equal(.72 * Bateman(12, rate, .41) * 1e6 / 140, result.At(Start.AddHours(12)).Exogenous, 9);
        var end = .72 * Bateman(48, rate, .41) * 1e6 / 140;
        Assert.Equal(end, result.At(Start.AddHours(48)).Exogenous, 9);
        Assert.Equal(end * Math.Exp(-.41 * 3), result.At(Start.AddHours(51)).Exogenous, 9);
    }

    [Theory]
    [InlineData("HRTDB", .0096, .55, 1.3)]
    [InlineData("Featherline", .0096, .55, 1.3)]
    [InlineData("Oyama", .03, .5, 1)]
    [InlineData("Recorder", .0051, .6, 2)]
    public void Patch_GenericTestosteroneUsesLoadOrDailyRate(string set, double absorption, double clearance, double volume)
    {
        var request = Request(EstimationTarget.Testosterone) with { ParameterSetId = set };
        var patch = Log(TransdermalPatch, Start);
        patch.RecordAdministration(new()
        {
            Route = TransdermalPatch, Device = new("Testosterone", "T", 10), Unit = MedicationDoseUnit.Patch,
            Quantity = 1, Administration = new() { Patch = new(PlannedWearHours: 12) },
        });
        var load = HormoneEstimator.Run(request, [patch]);
        Assert.True(load.At(Start.AddHours(14)).UsesPlannedWear);
        var expected = 10 * Bateman(12, absorption, clearance) * Math.Exp(-2 * clearance) * 1e5 / (70 * volume);
        Assert.Equal(expected, load.At(Start.AddHours(14)).Exogenous, 9);

        patch.Administration = new() { Patch = new(4000) };
        var rate = HormoneEstimator.Run(request, [patch, Removal(patch, Start.AddHours(24))]);
        var applied = Assert.Single(rate.AppliedParameters);
        Assert.Equal(0, applied.Route.FastRate);
        Assert.Null(applied.ActiveMassMg);
        Assert.Empty(rate.DoseDiagnostics);
        Assert.Equal(4000d / 24000 * (1 - Math.Exp(-12 * clearance)) / clearance * 1e5 / (70 * volume),
            rate.At(Start.AddHours(12)).Exogenous, 9);
    }

    [Theory]
    [InlineData("HRTDB", "Androderm", 4000, 3.5078419552373226)]
    [InlineData("Recorder", "Androderm", 4000, 3.5078419552373226)]
    [InlineData("Recorder", "Other", 4000, 1)]
    [InlineData("HRTDB", "Androderm", 2000, 1)]
    [InlineData("HRTDB", "Other", 4000, 1)]
    [InlineData("Oyama", "Androderm", 4000, 1)]
    public void Patch_BrandSelectsSpecializedExposureOnlyForMatchingRate(string set, string brand, int rate, double exposure)
    {
        var product = Product("T");
        product.BrandName = brand;
        product.PatchReleaseMcgPerDay = rate;
        var patch = Patch(product, Start);
        var request = Request(EstimationTarget.Testosterone) with { ParameterSetId = set };
        var result = HormoneEstimator.Run(request, [patch]);
        Assert.Equal(exposure, Assert.Single(result.AppliedParameters).Route.FastExposure);
        patch.Administration = new() { Patch = new(1000) };
        Assert.Equal(1, Assert.Single(HormoneEstimator.Run(request, [patch]).AppliedParameters).Route.FastExposure);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Patch_OpenWearContinuesPastCutoffUntilRemovalIsKnown(bool useRate)
    {
        var patch = Log(TransdermalPatch, Start);
        patch.RecordAdministration(new()
        {
            Route = TransdermalPatch, Device = new("Estradiol", "E2", .72m), Quantity = 1, Unit = MedicationDoseUnit.Patch,
            Administration = useRate ? new() { Patch = new(50) } : new(),
        });
        var cutoff = Start.AddHours(12);
        var request = Request() with
        {
            AsOf = cutoff, Baseline = 10,
            RouteAdjustments = [new("E2", TransdermalPatch, "Synthetic") { AbsorptionRateMultiplier = 2 }],
        };
        var removal = Removal(patch, Start.AddHours(6));
        removal.CreatedAt = Start.AddHours(18);
        var result = HormoneEstimator.Run(request, [patch, removal]);
        Assert.Contains(result.DoseDiagnostics, d => d.Issue == DoseIssue.PatchWearOpen);
        Assert.Null(Assert.Single(result.AppliedParameters).PatchWearHours);
        var expected = useRate ? 50d / 24000 * (1 - Math.Exp(-12 * .41)) / .41 : .72 * Bateman(12, .007, .41);
        Assert.Equal(expected * 1e6 / 140, result.At(cutoff).Exogenous, 9);
        Assert.NotNull(result.At(cutoff).Total);
        Assert.False(result.At(cutoff).UsesPlannedWear);
        var forecast = result.At(Start.AddHours(24));
        var expectedForecast = useRate ? 50d / 24000 * (1 - Math.Exp(-24 * .41)) / .41 : .72 * Bateman(24, .007, .41);
        Assert.Equal(expectedForecast * 1e6 / 140, forecast.Exogenous, 9);
        Assert.Equal(10 + forecast.Exogenous, forecast.Total);
        Assert.False(forecast.HasIncompleteHistory);
        Assert.False(forecast.UsesPlannedWear);
        Assert.Equal(forecast, HormoneEstimator.Run(request, [patch]).At(forecast.At));

        var refreshed = HormoneEstimator.Run(request with { AsOf = removal.CreatedAt }, [patch, removal]);
        Assert.Equal(6, Assert.Single(refreshed.AppliedParameters).PatchWearHours);
        Assert.DoesNotContain(refreshed.DoseDiagnostics, d => d.Issue == DoseIssue.PatchWearOpen);
        Assert.True(refreshed.At(cutoff).Exogenous < result.At(cutoff).Exogenous);
        Assert.NotNull(refreshed.At(removal.CreatedAt.AddDays(1)).Total);
    }

    [Fact]
    public void Patch_CutoffLimitOnlyChangesOpenWearForecasts()
    {
        var product = Product("E2");
        product.PatchReleaseMcgPerDay = 50;
        var patch = Patch(product, Start);
        var cutoff = Start.AddHours(12);
        var at = Start.AddHours(24);
        var preference = new EstimationPreference
        {
            ProfileId = _profileId, TargetId = "Estradiol", AlgorithmId = "DualDepot",
            ParameterSetId = "HRTDB", CalibrationMethodId = "None",
            Settings = [new() { Name = "Baseline", DecimalValue = 10 }],
        };
        var input = new ConcentrationInput(cutoff, 70, [patch]);
        var limitedInput = input with { LimitOpenPatchWearToCutoff = true };
        var ongoing = HormoneEstimator.Engine.Run(preference, input);
        var limited = HormoneEstimator.Engine.Run(preference, limitedInput);

        Assert.Equal(ongoing.At(cutoff), limited.At(cutoff));
        Assert.NotNull(limited.At(cutoff).Total);
        Assert.Equal(DoseIssue.PatchWearOpen, Assert.Single(limited.DoseDiagnostics).Issue);
        Assert.Null(Assert.Single(limited.AppliedParameters).PatchWearHours);
        var forecast = limited.At(at);
        Assert.Equal(limited.At(cutoff).Exogenous * Math.Exp(-12 * .41), forecast.Exogenous, 9);
        Assert.True(forecast.HasIncompleteHistory);
        Assert.Null(forecast.Total);

        patch.Administration = new() { Patch = new(PlannedWearHours: 18) };
        var planned = HormoneEstimator.Engine.Run(preference, limitedInput).At(at);
        Assert.Equal(HormoneEstimator.Engine.Run(preference, input).At(at), planned);
        Assert.True(planned.UsesPlannedWear);
        Assert.False(planned.HasIncompleteHistory);
    }

    [Fact]
    public void Patch_EstimatedMassDoesNotSupplyAnExactLoad()
    {
        var patch = Patch(BuiltInMedicationCatalog.Find("estrana-0-72-mg")!.CreateMedication(_profileId), Start);
        patch.IsDoseEstimated = true;
        var result = HormoneEstimator.Run(Request(), [patch]);
        Assert.Empty(result.AppliedParameters);
        Assert.Equal(DoseIssue.UnknownOrEstimatedMass, Assert.Single(result.DoseDiagnostics).Issue);
    }

    [Fact]
    public void Patch_DuplicateRemovalsDoNotBecomeOpenWear()
    {
        var patch = Patch(BuiltInMedicationCatalog.Find("estrana-0-72-mg")!.CreateMedication(_profileId), Start);
        var result = HormoneEstimator.Run(Request(), [patch, Removal(patch, Start.AddHours(2)), Removal(patch, Start.AddHours(3))]);
        Assert.Empty(result.AppliedParameters);
        Assert.Equal(DoseIssue.MissingOrInvalidWearInterval, Assert.Single(result.DoseDiagnostics).Issue);
    }

    [Fact]
    public void Patch_NoRateOrLoad_LeavesPartialCurve()
    {
        var patch = Patch(Product("E2"), Start);
        var result = HormoneEstimator.Run(Request() with { Baseline = 23 }, [patch]);

        Assert.Equal(DoseIssue.MissingReleaseRate, Assert.Single(result.DoseDiagnostics).Issue);
        Assert.True(result.At(Start.AddHours(1)).HasIncompleteHistory);
        Assert.Null(result.At(Start.AddHours(1)).Total);
    }

    [Fact]
    public void Patch_LateRemoval_DoesNotChangePriorProjection_AndPlannedWearIsFlagged()
    {
        var product = Product("E2");
        product.PatchReleaseMcgPerDay = 100;
        var patch = Patch(product, Start);
        patch.Administration = new() { Patch = new(PlannedWearHours: 24) };
        var removal = Removal(patch, Start.AddHours(12));
        removal.CreatedAt = Start.AddHours(20);
        var request = Request() with { AsOf = Start.AddHours(16) };

        var snapshot = HormoneEstimator.Run(request, [patch]);
        var replay = HormoneEstimator.Run(request, [patch, removal]);
        var refreshed = HormoneEstimator.Run(request with { AsOf = Start.AddHours(21) }, [patch, removal]);
        var at = Start.AddHours(17);

        Assert.Equal(snapshot.At(at), replay.At(at));
        Assert.True(replay.At(at).UsesPlannedWear);
        Assert.False(refreshed.At(at).UsesPlannedWear);
        Assert.True(refreshed.At(at).Exogenous < replay.At(at).Exogenous);
    }

    [Fact]
    public void Sublingual_PresetsStoreMinutesAndCustomDurationsInterpolate()
    {
        Assert.Equal(new SublingualDetails(2), SublingualDetails.Quick);
        Assert.Equal(new SublingualDetails(5), SublingualDetails.Casual);
        Assert.Equal(new SublingualDetails(10), SublingualDetails.Standard);
        Assert.Equal(new SublingualDetails(15), SublingualDetails.Strict);

        var dose = Direct(Sublingual, "E2", 1);
        dose.Administration = new() { Sublingual = new(7.5m) };
        var result = HormoneEstimator.Run(Request(), [dose]);
        Assert.Equal(.045, Assert.Single(result.AppliedParameters).Route.FastFraction, 12);
        var fixedModel = HormoneEstimator.Run(Request() with { ParameterSetId = "Featherline" }, [dose]);
        Assert.Equal(.08, Assert.Single(fixedModel.AppliedParameters).Route.FastFraction);
    }

    [Theory]
    [InlineData(1, .0075, .01)]
    [InlineData(2, .0075, .01)]
    [InlineData(4, .0225, .03)]
    [InlineData(5, .03, .04)]
    [InlineData(9, .054, .096)]
    [InlineData(10, .06, .11)]
    [InlineData(14, .102, .166)]
    [InlineData(15, .1125, .18)]
    [InlineData(20, .1125, .18)]
    public void Sublingual_DefaultUsesKiraHoldTiersOnlyForE2(int minutes, double kiraFraction, double recorderFraction)
    {
        var e2 = Direct(Sublingual, "E2", 1);
        e2.Administration = new() { Sublingual = new(minutes) };
        var ev = Direct(Sublingual, "EV", 1);
        ev.Administration = new() { Sublingual = new(minutes) };
        var request = Request();
        var baseline = HormoneEstimator.Run(request, [e2, ev]);
        var recorder = HormoneEstimator.Run(request with { ParameterSetId = "Recorder" }, [e2, ev]);
        var kira = HormoneEstimator.Run(request with { ParameterSetId = "Kira" }, [e2]);

        Assert.Equal("HRTDB", baseline.ParameterSet.Id);
        var baselineE2 = Assert.Single(baseline.AppliedParameters, applied => applied.LogId == e2.Id).Route;
        var recorderE2 = Assert.Single(recorder.AppliedParameters, applied => applied.LogId == e2.Id).Route;
        Assert.Equal(kiraFraction, baselineE2.FastFraction, 12);
        Assert.Equal(kiraFraction, Assert.Single(kira.AppliedParameters).Route.FastFraction, 12);
        Assert.Equal(recorderFraction, recorderE2.FastFraction, 12);
        Assert.Equal(recorderE2.SlowRate, baselineE2.SlowRate);
        Assert.Equal(recorderE2.FastEliminationRate, baselineE2.FastEliminationRate);
        Assert.Equal(recorderE2.SwallowedRecyclingExposure, baselineE2.SwallowedRecyclingExposure);
        var baselineEv = Assert.Single(baseline.AppliedParameters, applied => applied.LogId == ev.Id).Route;
        Assert.Equal(recorderFraction, baselineEv.FastFraction, 12);
        Assert.Equal(Assert.Single(recorder.AppliedParameters, applied => applied.LogId == ev.Id).Route, baselineEv);
    }

    [Fact]
    public void Sublingual_DefaultUsesRecorderRatesAndRespectsAnExplicitMucosalFraction()
    {
        var dose = Direct(Sublingual, "E2", 1);
        dose.Administration = new() { Sublingual = new(10) };
        var request = Request();
        var baseline = HormoneEstimator.Run(request, [dose]);
        var adjusted = HormoneEstimator.Run(request with
        {
            RouteAdjustments = [new("E2", Sublingual, "Synthetic fraction override") { FastFraction = .08 }],
        }, [dose]);

        var fast = Bateman(1, 1.8, .41);
        var slow = .03 * Bateman(1, .32, .41);
        var at = Start.AddHours(1);
        Assert.Equal((.06 * fast + .94 * slow) * 1e6 / 140, baseline.At(at).Exogenous, 8);
        Assert.Equal((.08 * fast + .92 * slow) * 1e6 / 140, adjusted.At(at).Exogenous, 8);
    }

    [Fact]
    public void OralTestosterone_UsesLagForTlando_AndRejectsOtherFormulations()
    {
        var tlandoProduct = Product("TU");
        tlandoProduct.BrandName = "TLANDO";
        tlandoProduct.CompoundInfo = new() { Ingredients = [new("Testosterone undecanoate", "TU", 112.5m, MedicationDoseUnit.Capsule)] };
        var tlando = ProductDose(tlandoProduct, Oral, 225);
        var andriol = ProductDose(BuiltInMedicationCatalog.Find("andriol-testocaps-40-mg")!.CreateMedication(_profileId), Oral, 40);
        var request = Request(EstimationTarget.Testosterone);
        var supported = HormoneEstimator.Run(request, [tlando]);
        var unsupported = HormoneEstimator.Run(request, [andriol]);

        Assert.Equal(0, supported.At(Start.AddHours(2.75)).Exogenous);
        Assert.InRange(supported.At(Start.AddHours(5)).Exogenous, 970, 990);
        Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, Assert.Single(unsupported.DoseDiagnostics).Issue);
        Assert.True(unsupported.At(Start.AddHours(5)).HasIncompleteHistory);
    }

    [Fact]
    public void LayeredGel_MatchesCatalogFormulation_AndPreservesSkinReservoirAfterWash()
    {
        var product = BuiltInMedicationCatalog.Find("oestrogel-pump-0-06-percent")!.CreateMedication(_profileId);
        var log = ProductDose(product, TransdermalGel, 1.5m);
        log.Administration = new() { Site = new(BodyRegion.UpperArm) };
        var request = Request() with { Model = EstimationModel.DualDepotWithLayeredGel };
        var unwashed = HormoneEstimator.Run(request, [log]);
        Assert.Equal([DoseIssue.DefaultGelAreaUsed, DoseIssue.UncertainLayeredGelExposure],
            unwashed.DoseDiagnostics.Select(diagnostic => diagnostic.Issue).ToArray());

        log.Administration = log.Administration with { Gel = new(750, 1) };
        var washed = HormoneEstimator.Run(request, [log]);
        var switchNotAllowed = HormoneEstimator.Run(Request(), [log]);
        var after = Start.AddHours(4);

        Assert.Equal(unwashed.At(Start.AddHours(1)), washed.At(Start.AddHours(1)));
        Assert.Equal(DoseIssue.UncertainLayeredGelExposure, Assert.Single(washed.DoseDiagnostics).Issue);
        Assert.False(washed.At(after).HasIncompleteHistory);
        Assert.InRange(washed.At(after).Exogenous, 1, unwashed.At(after).Exogenous - 1);
        Assert.Equal(DoseIssue.UnsupportedGelApplication, Assert.Single(switchNotAllowed.DoseDiagnostics).Issue);
    }

    [Fact]
    public void LayeredGel_DoesNotBorrowKineticsForOtherStrengthsOfSameBrand()
    {
        var product = Product("E2");
        product.BrandName = "Oestrogel";
        product.CompoundInfo = new() { Ingredients = [new("Estradiol", "E2", 1, MedicationDoseUnit.Gram)] };
        var log = ProductDose(product, TransdermalGel, 1);
        log.Administration = new() { Site = new(BodyRegion.Arm) };
        var result = HormoneEstimator.Run(Request() with { Model = EstimationModel.DualDepotWithLayeredGel }, [log]);

        Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, Assert.Single(result.DoseDiagnostics).Issue);
    }

    [Fact]
    public void LayeredGel_PenetrationAndExposureCanBeAdjustedIndependently()
    {
        var product = BuiltInMedicationCatalog.Find("oestrogel-pump-0-06-percent")!.CreateMedication(_profileId);
        var log = ProductDose(product, TransdermalGel, 1.5m);
        log.Administration = new() { Site = new(BodyRegion.Arm) };
        log.Administration = log.Administration with { Gel = new(750) };
        var request = Request() with { Model = EstimationModel.DualDepotWithLayeredGel };
        var adjustment = new RouteAdjustment("E2", TransdermalGel, "Synthetic sensitivity test");
        var at = Start.AddHours(3);
        var original = HormoneEstimator.Run(request, [log]).At(at).Exogenous;

        var scaledExposure = HormoneEstimator.Run(request with
            { RouteAdjustments = [adjustment with { ExposureMultiplier = 2 }] }, [log]);
        var scaledPenetration = HormoneEstimator.Run(request with
            { RouteAdjustments = [adjustment with { GelPenetrationMultiplier = 2 }] }, [log]);

        Assert.Equal(2 * original, scaledExposure.At(at).Exogenous, 8);
        Assert.InRange(scaledPenetration.At(at).Exogenous, original + .01, 2 * original - .01);
    }

    [Fact]
    public void TestosteroneGel_UsesLabelFormulationFromCatalog()
    {
        var product = BuiltInMedicationCatalog.Find("androgel-pump-1-62-percent")!.CreateMedication(_profileId);
        var log = ProductDose(product, TransdermalGel, 40.5m);
        log.Administration = new() { Site = new(BodyRegion.Shoulder) };
        var result = HormoneEstimator.Run(Request(EstimationTarget.Testosterone), [log]);

        const double kAbs = .05534590723252352;
        const double kElim = .6;
        var fraction = kAbs * (Math.Exp(-4 * kAbs) - Math.Exp(-4 * kElim)) / (kElim - kAbs);
        Assert.Empty(result.DoseDiagnostics);
        Assert.Equal(40.5 * .22613930825011333 * fraction * 1e5 / 140, result.At(Start.AddHours(4)).Exogenous, 8);
    }

    [Fact]
    public void Estimate_UnknownTimeIsNotMidnight_AndAnUnknownMassIsNotACompleteCurve()
    {
        var earlier = Direct(Oral, "E2", 1);
        earlier.Date = earlier.Date.AddDays(-1);
        var dateOnly = Direct(IntramuscularInjection, "EV", 5);
        dateOnly.Time = null;
        var massUnknown = ProductDose(Product("E2"), Oral, null, Start.AddHours(1));

        var result = HormoneEstimator.Run(Request(), [massUnknown, earlier, dateOnly]);
        var sameDay = result.At(Start.AddHours(-4));

        Assert.Equal([DoseIssue.UnknownOrEstimatedTime, DoseIssue.UnknownOrEstimatedMass],
            result.DoseDiagnostics.Select(diagnostic => diagnostic.Issue).ToArray());
        Assert.True(sameDay.HasIncompleteHistory);
        Assert.Equal(HormoneEstimator.Run(Request(), [earlier]).At(sameDay.At).Exogenous, sameDay.Exogenous);
        Assert.False(result.At(Start.AddDays(-1)).HasIncompleteHistory);
    }

    [Fact]
    public void Calibration_TestosteroneRequiresBaseline_AndConvertsMolarLabAtCollectionInstant()
    {
        var dose = Direct(IntramuscularInjection, "TC", 200);
        var request = Request(EstimationTarget.Testosterone);
        var population = HormoneEstimator.Run(request, [dose]);
        var collected = Start.AddHours(54).AddMinutes(13);
        var total = 115 + 1.4 * population.At(collected).Exogenous;
        var molar = LabUnitConverter.Convert((decimal)total, LabUnit.NgPerDl, LabUnit.NmolPerL,
            LabUnitConverter.MolecularWeights.Testosterone);
        var report = Report(collected, collected.AddHours(3), molar, LabUnit.NmolPerL);
        var calibrating = request with { Calibration = CalibrationMethod.Amplitude };

        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(calibrating, [dose], [report]));
        var fitted = HormoneEstimator.Run(calibrating with { Baseline = 115 }, [dose], [report]);
        var diagnostic = Assert.Single(fitted.LabDiagnostics);

        Assert.Equal(CalibrationStatus.AmplitudeFitted, fitted.CalibrationStatus);
        Assert.Equal(1.4, fitted.Amplitude, 5);
        Assert.Equal(collected, diagnostic.CollectedAt);
        Assert.Equal(total, diagnostic.Observed!.Value, 7);
        Assert.InRange(diagnostic.Residual!.Value, -.001, .001);
        Assert.Equal(fitted.At(collected).Total, diagnostic.Predicted);
    }

    [Fact]
    public void Calibration_ReportsAndDosesEnteredAfterCutoff_DoNotAffectFit()
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var lateDose = Direct(IntramuscularInjection, "EV", 50);
        lateDose.CreatedAt = Start.AddHours(49);
        var available = Report(Start.AddHours(24), Start.AddHours(30), 250);
        var notIssued = Report(Start.AddHours(20), Start.AddHours(49), 4000);
        var notEntered = Report(Start.AddHours(26), Start.AddHours(27), 5000);
        notEntered.Items[0].CreatedAt = Start.AddHours(52);
        var request = Request() with { AsOf = Start.AddHours(48).ToOffset(TimeSpan.FromHours(8)),
            Calibration = CalibrationMethod.Amplitude, Baseline = 20 };

        var original = HormoneEstimator.Run(request, [dose], [available]);
        var replay = HormoneEstimator.Run(request, [dose, lateDose], [available, notIssued, notEntered]);

        Assert.Equal(TimeSpan.Zero, replay.Request.AsOf.Offset);
        Assert.Equal(original.At(Start.AddHours(200)), replay.At(Start.AddHours(200)));
        Assert.Equal(original.Amplitude, replay.Amplitude);
        Assert.Equal(2, replay.LabDiagnostics.Count(lab => lab.Disposition == LabDisposition.NotAvailableAtCutoff));
        Assert.Equal(DoseIssue.NotAvailableAtCutoff, Assert.Single(replay.DoseDiagnostics).Issue);
    }

    [Fact]
    public void Calibration_AnEditedDoseCannotBeReplayedFromItsCurrentVersion()
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        dose.UpdatedAt = Start.AddHours(50);
        dose.Date = dose.Date.AddDays(1);
        var report = Report(Start.AddHours(24), Start.AddHours(30), 200);
        var request = Request() with { AsOf = Start.AddHours(36), Calibration = CalibrationMethod.Amplitude, Baseline = 20 };

        var result = HormoneEstimator.Run(request, [dose], [report]);

        Assert.Equal(DoseIssue.VersionUnverifiable, Assert.Single(result.DoseDiagnostics).Issue);
        Assert.Equal(LabDisposition.IncompleteDoseHistory, Assert.Single(result.LabDiagnostics).Disposition);
        Assert.Equal(CalibrationStatus.NoInformativeSamples, result.CalibrationStatus);
    }

    [Fact]
    public void Calibration_ClustersNearbySamples_AndRefusesUnsupportedShape()
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var closeLabs = new[] { 12, 13, 15, 16 }.Select(hours =>
            Report(Start.AddHours(hours), Start.AddHours(hours + 1), 100));
        var request = Request() with { Calibration = CalibrationMethod.AmplitudeAndAbsorption, Baseline = 10 };

        var result = HormoneEstimator.Run(request, [dose], closeLabs);

        Assert.Equal(CalibrationStatus.AbsorptionNotIdentifiable, result.CalibrationStatus);
        Assert.Equal(AbsorptionDiagnostic.TooFewIndependentSamples, result.AbsorptionEvidence);
        Assert.Equal(1, result.IndependentSampleClusters);
        Assert.Equal(1, result.DepotAbsorption);
        Assert.NotEqual(1, result.Amplitude);
    }

    [Fact]
    public void Calibration_DifferentCollectionTimesWithoutAnyDepot_CannotIdentifyDepotAbsorption()
    {
        var doses = new[] { 0, 24, 48 }.Select(hours => Direct(Oral, "E2", 1, Start.AddHours(hours)));
        var reports = new[] { 2, 26, 50 }.Select(hours => Report(Start.AddHours(hours), Start.AddHours(hours + 1), 65));
        var request = Request() with { Calibration = CalibrationMethod.AmplitudeAndAbsorption, Baseline = 10 };

        var result = HormoneEstimator.Run(request, doses, reports);

        Assert.All(result.LabDiagnostics, lab => Assert.Equal(LabDisposition.Used, lab.Disposition));
        Assert.Equal(CalibrationStatus.AbsorptionNotIdentifiable, result.CalibrationStatus);
        Assert.Equal(AbsorptionDiagnostic.NoDepotContribution, result.AbsorptionEvidence);
        Assert.Equal(1, result.DepotAbsorption);
    }

    [Fact]
    public void CalibrationOptions_RespectAmplitudeBoundAndMinimumPredictedContribution()
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var collected = Start.AddHours(48);
        var lab = Report(collected, collected.AddHours(1), 1000);
        var request = Request() with
        {
            Calibration = CalibrationMethod.Amplitude,
            Baseline = 20,
            CalibrationOptions = new() { MaximumAmplitudeFold = 1.2 },
        };

        var bounded = HormoneEstimator.Run(request, [dose], [lab]);
        var filtered = HormoneEstimator.Run(request with
            { CalibrationOptions = request.CalibrationOptions with { MinimumDrugContribution = 400 } }, [dose], [lab]);

        Assert.Equal(1.2, bounded.Amplitude, 10);
        Assert.True(bounded.AmplitudeAtBound);
        Assert.Equal(CalibrationStatus.NoInformativeSamples, filtered.CalibrationStatus);
        Assert.Equal(LabDisposition.InsufficientDrugContribution, Assert.Single(filtered.LabDiagnostics).Disposition);
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with
            { CalibrationOptions = new() { MinimumAbsorptionClusters = 2 } }, [dose], [lab]));
    }

    [Fact]
    public void CalibrationOptions_NarrowResidualScale_ResolvesTheBetterAmplitudeMinimum()
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var request = Request() with { ParameterSetId = "Kira" };
        var population = HormoneEstimator.Run(request, [dose]);
        var reports = new[] { (24, 1.10), (48, 1.10), (72, 1.47) }.Select(point =>
        {
            var at = Start.AddHours(point.Item1);
            return Report(at, at.AddHours(1), (decimal)(10 + point.Item2 * population.At(at).Exogenous));
        });

        var result = HormoneEstimator.Run(request with
        {
            Calibration = CalibrationMethod.Amplitude,
            Baseline = 10,
            CalibrationOptions = new() { MaximumAmplitudeFold = 100, LogResidualScale = .01 },
        }, [dose], reports);

        Assert.Equal(CalibrationStatus.AmplitudeFitted, result.CalibrationStatus);
        Assert.InRange(result.Amplitude, 1.10, 1.103);
    }

    [Fact]
    public void CalibrationOptions_UseConfiguredClusteringWithoutBypassingEvidenceFloor()
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var labs = new[] { 12, 15, 18 }.Select(hours => Report(Start.AddHours(hours), Start.AddHours(hours + 1), 180)).ToArray();
        var request = Request() with { Calibration = CalibrationMethod.AmplitudeAndAbsorption, Baseline = 10 };

        var original = HormoneEstimator.Run(request, [dose], labs);
        var custom = HormoneEstimator.Run(request with
        {
            CalibrationOptions = new() { SampleClusterWidth = TimeSpan.FromHours(3), MinimumAbsorptionClusters = 4 }
        }, [dose], labs);

        Assert.Equal(2, original.IndependentSampleClusters);
        Assert.Equal(3, custom.IndependentSampleClusters);
        Assert.Equal(AbsorptionDiagnostic.TooFewIndependentSamples, custom.AbsorptionEvidence);
    }

    [Fact]
    public void Calibration_StudentTLossLimitsInfluenceOfAnExtremeAssayOutlier()
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var population = HormoneEstimator.Run(Request(), [dose]);
        var request = Request() with { Calibration = CalibrationMethod.Amplitude, Baseline = 10 };
        var reports = new[] { 12, 24, 36, 48, 60 }.Select(hours =>
        {
            var at = Start.AddHours(hours);
            var factor = hours == 60 ? 12 : 1.5;
            return Report(at, at.AddHours(1), (decimal)(10 + factor * population.At(at).Exogenous));
        });

        var result = HormoneEstimator.Run(request, [dose], reports);

        Assert.InRange(result.Amplitude, 1.5, 1.6);
        Assert.True(result.LabDiagnostics[^1].Residual > 1000);
    }

    [Fact]
    public void Calibration_RecoversSyntheticAmplitudeAndAbsorptionFromSeparatelyCalculatedCurve()
    {
        var dose = Direct(IntramuscularInjection, "EV", 12);
        var request = Request() with { Calibration = CalibrationMethod.AmplitudeAndAbsorption, Baseline = 20 };
        var reports = new[] { 4, 16, 30, 48, 72, 96, 120, 144, 168, 192, 240 }.Select(hours =>
        {
            const double scale = 1.5;
            var chain = .4 * Chain(hours, scale * .0216, .07, .041) + .6 * Chain(hours, scale * .0138, .07, .041);
            var total = 20 + 1.25 * 12 * (272.38 / 356.5) * .062258288229969413 * chain * 1e6 / 140;
            return Report(Start.AddHours(hours), Start.AddHours(hours + 1), (decimal)total);
        });

        var fitted = HormoneEstimator.Run(request, [dose], reports);

        Assert.Equal(CalibrationStatus.AmplitudeAndAbsorptionFitted, fitted.CalibrationStatus);
        Assert.Equal(AbsorptionDiagnostic.Identified, fitted.AbsorptionEvidence);
        Assert.Equal(1.25, fitted.Amplitude, 4);
        Assert.Equal(1.5, fitted.DepotAbsorption, 4);
        var parameters = Assert.Single(fitted.AppliedParameters);
        Assert.Equal(fitted.DepotAbsorption * .0216, parameters.Route.FastRate);
        Assert.Equal(fitted.DepotAbsorption * .0138, parameters.Route.SlowRate);
        Assert.All(fitted.LabDiagnostics, lab => Assert.InRange(lab.Residual!.Value, -.01, .01));
    }

    [Fact]
    public void Calibration_ExplainsCensoredDateOnlyUnissuedAndExcludedLabResults()
    {
        var collected = Start.AddHours(24);
        var issued = collected.AddHours(2);
        var censored = Report(collected, issued, 50);
        censored.Items[0].ReportedValue = "<50";
        var dateOnly = Report(collected, issued, 200);
        dateOnly.CollectionTime = null;
        var unissued = Report(collected, issued, 200);
        unissued.ReportTime = null;
        var invalid = Report(collected, issued, 200);
        invalid.ReportTime = TimeOnly.FromDateTime(collected.AddHours(-1).UtcDateTime);
        var excluded = Report(collected, issued, 200);
        excluded.Items[0].CalibrationReview = CalibrationReview.Excluded;
        var saliva = Report(collected, issued, 200);
        saliva.Specimen = "Saliva";
        var mismatched = Report(collected, issued, 200);
        mismatched.Items[0].ReportId = Guid.NewGuid();
        var request = Request() with { Calibration = CalibrationMethod.Amplitude, Baseline = 10 };

        var result = HormoneEstimator.Run(request, [Direct(IntramuscularInjection, "EV", 5)],
            [censored, dateOnly, unissued, invalid, excluded, saliva, mismatched]);

        Assert.Equal(CalibrationStatus.AmplitudeFitted, result.CalibrationStatus);
        var used = Assert.Single(result.LabDiagnostics, sample => sample.Disposition == LabDisposition.Used);
        Assert.Equal(unissued.Items[0].Id, used.ItemId);
        Assert.Equal(issued, used.AvailableAt);
        Assert.Equal(200, result.At(collected).Total!.Value, 4);
        Assert.Null(unissued.ReportTime);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == censored.Items[0].Id && sample.Disposition == LabDisposition.NonQuantitativeResult);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == dateOnly.Items[0].Id && sample.Disposition == LabDisposition.UnknownCollectionTime);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == invalid.Items[0].Id && sample.Disposition == LabDisposition.UnknownOrInvalidReportTime);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == excluded.Items[0].Id && sample.Disposition == LabDisposition.ExcludedByReview);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == saliva.Items[0].Id && sample.Disposition == LabDisposition.UnsupportedSpecimen);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == mismatched.Items[0].Id && sample.Disposition == LabDisposition.MismatchedReport);
    }

    [Theory]
    [InlineData(EstimationTarget.CyproteroneAcetate, "CPA", 100, 3, 284.9988856537512)]
    [InlineData(EstimationTarget.CyproteroneAcetate, "CPA", 100, 72, 21.396698149005772)]
    [InlineData(EstimationTarget.Bicalutamide, "BICA", 50, 31, 266.71629422188744)]
    [InlineData(EstimationTarget.Bicalutamide, "BICAL", 50, 72, 228.35572764619926)]
    public void OralAntiandrogen_MatchesOyama(EstimationTarget hormone, string code, int mass, int hours, double expected)
    {
        var dose = Direct(Oral, code, mass);
        var request = Request(hormone) with { ParameterSetId = "Oyama", LabMarkerId = null };
        var result = HormoneEstimator.Run(request, [dose, Direct(Oral, "EV", 2)]);
        Assert.Equal(LabUnit.NgPerMl, result.Unit);
        Assert.Empty(result.DoseDiagnostics);
        Assert.Single(result.AppliedParameters);
        Assert.Equal(0, result.At(Start).Exogenous);
        Assert.Equal(expected, result.At(Start.AddHours(hours)).Total!.Value, 8);
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with { ParameterSetId = "Recorder" }, [dose]));
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with { Calibration = CalibrationMethod.Amplitude, Baseline = 0, LabMarkerId = _markerId }, [dose]));
        Assert.Throws<InvalidOperationException>(() => result.FreeTestosteroneAt(Start));
    }

    // Reference values from Oyama runSimulation and the Transmtf/Kira pk.ts kernels.
    [Theory]
    [InlineData("HRTDB", 284.9988856537512, 14.709283122050923, 266.71629422188744, 2544.405661035239)]
    [InlineData("Oyama", 284.9988856537512, 14.709283122050923, 266.71629422188744, 2544.405661035239)]
    [InlineData("Transmtf", 285.7974316979632, 14.323094355698817, 851.0538215111225, 8146.451470177394)]
    [InlineData("Kira", 285.7974316979632, 14.323094355698817, 851.0538215111225, 8146.451470177394)]
    public void OralModels_MatchSingleAndRepeatedDoses(string set, double cpaPeak, double cpaDay28,
        double bicaPeak, double bicaDay60)
    {
        var cpa = Request(EstimationTarget.CyproteroneAcetate) with
        {
            ParameterSetId = set, LabMarkerId = null, AsOf = Start.AddDays(60),
        };
        var bica = cpa with { Target = EstimationTarget.Bicalutamide };
        double Estimate(EstimationRequest request, string code, int mass, int count, double hours)
        {
            var doses = Enumerable.Range(0, count).Select(day => Direct(Oral, code, mass, Start.AddDays(day)));
            return HormoneEstimator.Run(request, doses).At(Start.AddHours(hours)).Total!.Value;
        }

        Assert.Equal(cpaPeak, Estimate(cpa, "CPA", 100, 1, 3), 8);
        Assert.Equal(cpaPeak * 70 / 40, Estimate(cpa with { BodyWeightKg = 40 }, "CPA", 100, 1, 3), 8);
        var cpaLow = set is "Transmtf" or "Kira" ? 4.97145470572695 : 4.891177484837635;
        Assert.Equal(cpaLow, Estimate(cpa, "CPA", 2, 1, 1.6), 8);
        Assert.Equal(cpaDay28, Estimate(cpa, "CPA", 10, 28, 28 * 24), 8);
        Assert.Equal(bicaPeak, Estimate(bica, "BICA", 50, 1, 31), 8);
        Assert.Equal(bicaDay60, Estimate(bica, "BICA", 50, 60, 60 * 24), 8);
        var expected = set is "Transmtf" or "Kira" ? bicaPeak : bicaPeak * 70 / 90;
        Assert.Equal(expected, Estimate(bica with { BodyWeightKg = 90 }, "BICA", 50, 1, 31), 8);
    }

    [Fact]
    public void OralAntiandrogen_IgnoresUnmatchedPatchRemovalAndRejectsFractionOverride()
    {
        var request = Request(EstimationTarget.CyproteroneAcetate) with { LabMarkerId = null };
        var removal = Removal(Log(TransdermalPatch, Start), Start);
        var result = HormoneEstimator.Run(request, [Direct(Oral, "CPA", 100), removal]);
        Assert.Empty(result.DoseDiagnostics);
        Assert.NotNull(result.At(Start.AddHours(3)).Total);
        var adjustment = new RouteAdjustment("CPA", Oral, "Test") { FastFraction = 1 };
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with { RouteAdjustments = [adjustment] }, []));
    }

    [Fact]
    public void OralAntiandrogen_SumsOnlyMatchingIngredientsAndReportsGaps()
    {
        var request = Request(EstimationTarget.CyproteroneAcetate) with { LabMarkerId = null };
        var mixed = Log(Oral, Start);
        mixed.CaptureDirectDose([new IngredientAmount("EV", "EV", 2), new IngredientAmount("CPA", "CPA", 1)]);
        var estradiol = HormoneEstimator.Run(Request(), [mixed]);
        Assert.Equal("EV", Assert.Single(estradiol.AppliedParameters).Route.CompoundCode);
        Assert.Empty(estradiol.DoseDiagnostics);
        var result = HormoneEstimator.Run(request, [mixed, Direct(Oral, "CPA", 1), Direct(Oral, "BICA", 50),
            Direct(Sublingual, "CPA", 1, Start.AddHours(4))]);
        Assert.Equal(5.699977713075024, result.At(Start.AddHours(3)).Total!.Value, 8);
        Assert.Null(result.At(Start.AddHours(5)).Total);
        Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, Assert.Single(result.DoseDiagnostics).Issue);
    }

    [Fact]
    public void FreeTestosterone_RequiresTotalAndUsesBindingProteins()
    {
        var request = Request(EstimationTarget.Testosterone);
        Assert.Null(HormoneEstimator.Run(request, []).FreeTestosteroneAt(Start));
        var result = HormoneEstimator.Run(request with { Baseline = 500 }, []);
        Assert.Equal(10.85157189862764, result.FreeTestosteroneAt(Start)!.Value, 9);
        var gap = Direct(Oral, "T", 1);
        gap.IsDoseUnknown = true;
        Assert.Null(HormoneEstimator.Run(request with { Baseline = 500 }, [gap]).FreeTestosteroneAt(Start));
        Assert.Equal(8.743516297038306, EstimationResult.FreeTestosterone(500, 45, 4), 9);
        Assert.Equal(0, EstimationResult.FreeTestosterone(0));
        Assert.Throws<ArgumentException>(() => EstimationResult.FreeTestosterone(500, -1));
        Assert.Throws<ArgumentException>(() => EstimationResult.FreeTestosterone(double.NaN));
    }

    [Fact]
    public void SavedOverrides_ReplaceGeneralAdjustmentAndIgnoreHistoricalParameters()
    {
        var product = Product("CPA");
        var model = new PersonalPkModel
        {
            ProfileId = _profileId, TargetId = "CyproteroneAcetate", AlgorithmId = "DualDepot",
            ParameterSetId = "Oyama", ModelName = "Test", ModelVersion = "1",
            Parameters = [new() { Name = "ExposureMultiplier", Values = [new() { Value = 99 }], Unit = "1" }],
        };
        PkRouteAdjustment Adjustment(Guid? medicationId, decimal multiplier) => new()
        {
            ModelId = model.Id, CompoundCode = "CPA", Route = Oral, MedicationId = medicationId, Source = "Test",
            Settings = [new() { Name = "ExposureMultiplier", DecimalValue = multiplier }],
        };
        model.RouteAdjustments = [Adjustment(null, 2), Adjustment(product.Id, 3)];
        var preference = new EstimationPreference
        {
            ProfileId = _profileId, TargetId = model.TargetId, AlgorithmId = model.AlgorithmId,
            ParameterSetId = model.ParameterSetId, PersonalPkModelId = model.Id, CalibrationMethodId = "None",
        };
        var input = new ConcentrationInput(Start.AddHours(3), 70, [Direct(Oral, "CPA", 100), ProductDose(product, Oral, 100)]);
        var result = HormoneEstimator.Engine.Run(preference, input, model);
        Assert.Equal(5 * 284.9988856537512, result.At(input.AsOf).Exogenous, 8);
        model.RouteAdjustments[0] = Adjustment(null, -1);
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Engine.Run(preference, input, model));
    }

    [Fact]
    public void ExternalAlgorithm_UsesTypedInputAndSettings()
    {
        var preference = new EstimationPreference
        {
            ProfileId = _profileId, TargetId = "External", AlgorithmId = "Scale", ParameterSetId = "Example",
            CalibrationMethodId = "Custom", Settings = [new() { Name = "Factor", DecimalValue = 2 }],
        };
        var engine = new EstimationEngine<decimal, decimal>(new Dictionary<string, EstimationEngine<decimal, decimal>.Algorithm>
        {
            ["Scale"] = (p, _, value) => value * p.Settings.Single().DecimalValue!.Value,
        });
        Assert.Equal(6, engine.Run(preference, 3));
        var input = new ConcentrationInput(Start, 70, []);
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Engine.Run(preference, input));
        preference.TargetId = "Testosterone";
        preference.AlgorithmId = "DualDepot";
        preference.ParameterSetId = "Oyama";
        preference.CalibrationMethodId = "None";
        preference.Settings =
        [
            new() { Name = "Baseline", DecimalValue = 500, Unit = "ng/dL" },
            new() { Name = "Shbg", DecimalValue = 40, Unit = "nmol/L" },
            new() { Name = "Albumin", DecimalValue = 4 },
        ];
        var result = HormoneEstimator.Engine.Run(preference, input);
        Assert.Equal(EstimationResult.FreeTestosterone(500, 40, 4), result.FreeTestosteroneAt(Start));
        foreach (var invalid in new EstimationSetting[]
        {
            new() { Name = "Baseline", DecimalValue = 1, Unit = "ng/mL" },
            new() { Name = "Unknown", DecimalValue = 1 },
            new() { Name = "Baseline", TextValue = "1" },
            new() { Name = "MinimumAbsorptionClusters", DecimalValue = 3.5m },
        })
        {
            preference.Settings = [invalid];
            Assert.ThrowsAny<ArgumentException>(() => HormoneEstimator.Engine.Run(preference, input));
        }
    }

    [Theory]
    [InlineData("Kira", 40, 45)]
    [InlineData("Kira", 45, 45)]
    [InlineData("Kira", 46.5, 46.125)]
    [InlineData("Kira", 48, 48)]
    [InlineData("Kira", 55, 55)]
    [InlineData("HRTDB", 40, 40)]
    public void EstradiolVolume_UsesSelectedWeightRule(string set, double kg, double effectiveKg)
    {
        var dose = Direct(Oral, "E2", 1);
        var request = Request() with { ParameterSetId = set, BodyWeightKg = 70 };
        var at = Start.AddHours(2);
        var reference = HormoneEstimator.Run(request, [dose]).At(at).Exogenous;
        var actual = HormoneEstimator.Run(request with { BodyWeightKg = kg }, [dose]).At(at).Exogenous;
        Assert.Equal(reference * 70 / effectiveKg, actual, 9);
    }

    [Fact]
    public void KiraVolume_UsesWeightAtSampleForCalibrationAndPrediction()
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var request = Request() with { ParameterSetId = "Kira", BodyWeightKg = 70, Baseline = 10 };
        var reference = HormoneEstimator.Run(request, [dose]);
        var sample = Start.AddHours(24);
        var expected = reference.At(sample).Exogenous * 70 / 45;
        var report = Report(sample, sample.AddHours(1), (decimal)(10 + expected), LabUnit.PgPerMl);
        var result = HormoneEstimator.Run(request with
        {
            Calibration = CalibrationMethod.Amplitude,
            WeightHistory = [new() { ProfileId = _profileId, Date = dose.Date.AddDays(1), Time = dose.Time,
                Weight = 40, WeightUnit = MassUnit.Kilogram }],
        }, [dose], [report]);

        Assert.Equal(1, result.Amplitude, 5);
        Assert.Equal(expected, result.At(sample).Exogenous, 5);
        var earlier = sample.AddHours(-1);
        Assert.Equal(reference.At(earlier).Exogenous, result.At(earlier).Exogenous, 5);
    }

    [Fact]
    public void WeightHistory_UsesOnlyKnownInstantsAndPrefersMeasurements()
    {
        var log = Direct(IntramuscularInjection, "EV", 5);
        var baseline = HormoneEstimator.Run(Request(), [log]);
        log.BodyWeightKg = 80;
        var measurement = new BodyMeasurementRecord
        {
            ProfileId = _profileId, Date = log.Date, Time = new(12, 0), Weight = 90, WeightUnit = MassUnit.Kilogram,
        };
        var simultaneous = Direct(Oral, "CPA", 1, Start.AddHours(3));
        simultaneous.BodyWeightKg = 60;
        var request = Request() with
        {
            WeightHistory =
            [
                measurement,
                new() { ProfileId = _profileId, Date = log.Date, Weight = 40, WeightUnit = MassUnit.Kilogram },
                new() { ProfileId = Guid.NewGuid(), Date = log.Date, Time = new(10, 0), Weight = 10, WeightUnit = MassUnit.Kilogram },
                new() { ProfileId = _profileId, Date = log.Date, Time = new(13, 0), Weight = 20,
                    WeightUnit = MassUnit.Kilogram, CreatedAt = Start.AddDays(30) },
            ],
        };
        var result = HormoneEstimator.Run(request, [log, simultaneous]);
        foreach (var (hour, weight) in new[] { (1, 80), (3, 90), (5, 90) })
        {
            var at = Start.AddHours(hour);
            Assert.Equal(baseline.At(at).Exogenous * 70 / weight, result.At(at).Exogenous, 9);
        }
        var conflict = new BodyMeasurementRecord
        {
            ProfileId = _profileId, Date = log.Date, Time = measurement.Time, Weight = 95, WeightUnit = MassUnit.Kilogram,
        };
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request with { WeightHistory = [measurement, conflict] }, [log]));
    }

    [Fact]
    public void SingleDoseInput_OverridesOnlyMatchingAlgorithmAndValidatesUnits()
    {
        var dose = Direct(Sublingual, "E2", 1);
        var request = Request() with
        {
            RouteAdjustments = [new("E2", Sublingual, "Example") { FastFraction = .08 }],
        };
        dose.EstimationInputs = [new("external", "FastFraction", .99m)];
        Assert.Equal(.08, Assert.Single(HormoneEstimator.Run(request, [dose]).AppliedParameters).Route.FastFraction);
        dose.EstimationInputs.Add(new(request.Model.ToString(), "FastFraction", .12m, "1"));
        Assert.Equal(.12, Assert.Single(HormoneEstimator.Run(request, [dose]).AppliedParameters).Route.FastFraction);
        dose.EstimationInputs[1] = dose.EstimationInputs[1] with { Unit = "mg" };
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request, [dose]));
    }

    [Fact]
    public void OyamaGel_UsesScrotalExposure()
    {
        var dose = Direct(TransdermalGel, "E2", 1.5m);
        var request = Request() with { ParameterSetId = "Oyama" };
        dose.Administration = new() { Site = new(BodyRegion.Thigh) };
        var thigh = HormoneEstimator.Run(request, [dose]);
        dose.Administration = new() { Site = new(BodyRegion.Scrotum) };
        var scrotal = HormoneEstimator.Run(request, [dose]);
        var at = Start.AddHours(24);
        Assert.True(thigh.At(at).Exogenous > 0);
        Assert.Equal(5 * thigh.At(at).Exogenous, scrotal.At(at).Exogenous, 8);
        Assert.DoesNotContain(scrotal.DoseDiagnostics, d => d.Issue == DoseIssue.UnrecognizedApplicationSite);
    }

    [Theory]
    [InlineData("Kira")]
    [InlineData("Transmtf")]
    public void GelCoApplication_UsesOnlyKnownReferenceFactors(string set)
    {
        var product = Product("E2");
        product.BrandName = "Divigel";
        product.CompoundInfo = new() { Ingredients = [new("Estradiol", "E2", 1, MedicationDoseUnit.Gram)] };
        var dose = ProductDose(product, TransdermalGel, 1);
        var request = Request() with { Model = EstimationModel.DualDepotWithLayeredGel, ParameterSetId = set };
        foreach (var (topical, factor) in new[] { (TopicalProduct.Sunscreen, .84), (TopicalProduct.Moisturizer, 1.38) })
        {
            dose.Administration = new() { Site = new(BodyRegion.Thigh), Gel = new(CoApplied: topical) };
            var result = HormoneEstimator.Run(request, [dose]);
            Assert.Equal(factor, Assert.Single(result.AppliedParameters).ExposureMultiplier);
        }
        dose.Administration = new() { Site = new(BodyRegion.Thigh) };
        var baseline = HormoneEstimator.Run(request, [dose]);
        dose.Administration = new() { Site = new(new("external.site")), Gel = new(CoApplied: new("external")) };
        var unknown = HormoneEstimator.Run(request, [dose]);
        Assert.Equal(baseline.At(Start.AddHours(2)), unknown.At(Start.AddHours(2)));
        Assert.Contains(unknown.DoseDiagnostics, d => d.Issue == DoseIssue.UnrecognizedApplicationSite);
        Assert.Contains(unknown.DoseDiagnostics, d => d.Issue == DoseIssue.UnmodeledTopicalProduct);
        dose.Administration = new();
        Assert.Empty(HormoneEstimator.Run(request, [dose]).AppliedParameters);
    }

    [Fact]
    public void DirectPatch_EstimatesFromReleaseRateWithoutLoadedMass()
    {
        var dose = Log(TransdermalPatch, Start);
        dose.RecordAdministration(new()
        {
            Route = TransdermalPatch, Device = new("Estradiol", "E2"), Unit = MedicationDoseUnit.Patch,
            Quantity = 1, Administration = new() { Patch = new(50) },
        });
        var request = Request() with { ParameterSetId = "Kira" };
        var result = HormoneEstimator.Run(request, [dose, Removal(dose, Start.AddDays(2))]);
        Assert.Null(Assert.Single(dose.Snapshot!.Ingredients).CompoundMassMg);
        Assert.Equal(48, Assert.Single(result.AppliedParameters).PatchWearHours);
        Assert.True(result.At(Start.AddDays(1)).Exogenous > 0);
    }

    [Theory]
    [InlineData("Kira", EstimationTarget.Estradiol, "E2", .3, 3, .41, .25, 140, 1e6, LabUnit.PgPerMl)]
    [InlineData("Kira", EstimationTarget.Testosterone, "T", 5.5, 2, .5, .08, 70, 1e5, LabUnit.NgPerDl)]
    [InlineData("HRTDB", EstimationTarget.Estradiol, "E2", .3, 3, .41, .25, 140, 1e6, LabUnit.PgPerMl)]
    [InlineData("HRTDB", EstimationTarget.Testosterone, "T", 5.5, 2, .5, .08, 70, 1e5, LabUnit.NgPerDl)]
    public void Intranasal_MatchesKiraFirstOrderCurve(string set, EstimationTarget target, string code,
        double mass, double absorption, double elimination, double exposure, double volume, double scale, LabUnit unit)
    {
        var dose = Direct(Intranasal, code, (decimal)mass);
        var result = HormoneEstimator.Run(Request(target) with { ParameterSetId = set }, [dose]);

        Assert.Empty(result.DoseDiagnostics);
        Assert.Equal(unit, result.Unit);
        Assert.Equal(0, result.At(Start).Exogenous);
        foreach (var hour in new[] { .25, 1, 4, 12 })
        {
            var expected = mass * exposure * Bateman(hour, absorption, elimination) * scale / volume;
            Assert.Equal(expected, result.At(Start.AddHours(hour)).Exogenous, 8);
        }
    }

    [Theory]
    [InlineData("Kira", EstimationTarget.Estradiol, "E2", .41, 140, 1e6)]
    [InlineData("Kira", EstimationTarget.Testosterone, "T", .5, 70, 1e5)]
    [InlineData("HRTDB", EstimationTarget.Estradiol, "E2", .41, 140, 1e6)]
    [InlineData("HRTDB", EstimationTarget.Testosterone, "T", .5, 70, 1e5)]
    public void Implant_MatchesKiraReleaseAndDecay(string set, EstimationTarget target, string code,
        double elimination, double volume, double scale)
    {
        const double mass = 50;
        var releaseHours = code == "E2" ? 180 * 24 : 24 / .0065;
        var dose = InsertImplant(code, (decimal)mass);
        var result = HormoneEstimator.Run(Request(target) with { ParameterSetId = set, Baseline = 0 }, [dose]);

        var applied = Assert.Single(result.AppliedParameters);
        Assert.Equal(mass, applied.ActiveMassMg);
        Assert.Equal(releaseHours, applied.Route.DefaultImplantReleaseHours);
        Assert.Equal(releaseHours, applied.ImplantReleaseHours);
        Assert.Equal(mass / releaseHours, applied.ImplantInputMgPerHour);
        Assert.Null(applied.PatchInputMgPerHour);
        Assert.Null(applied.PatchWearHours);
        Assert.Empty(result.DoseDiagnostics);
        Assert.Equal(0, result.At(Start).Exogenous);
        foreach (var hour in new[] { 2, releaseHours - 1, releaseHours + 2 })
        {
            var deliveredHours = Math.Min(hour, releaseHours);
            var expected = mass / releaseHours * (1 - Math.Exp(-elimination * deliveredHours)) / elimination
                * Math.Exp(-elimination * (hour - deliveredHours)) * scale / volume;
            var estimate = result.At(Start.AddHours(hour));
            Assert.False(estimate.HasIncompleteHistory);
            Assert.Equal(expected, estimate.Exogenous, 8);
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(12, 12)]
    [InlineData(36, 24)]
    public void Implant_LinkedRemovalCapsDeliveryWithoutChangingItsRate(int removalHours, int deliveryHours)
    {
        var request = Request() with { ParameterSetId = "Kira" };
        var dose = InsertImplant("E2", 50);
        dose.EstimationInputs.Add(new(request.Model.ToString(), "ImplantReleaseHours", 24, "h"));
        var other = InsertImplant("E2", 25);
        var removal = RemoveImplant(dose, Start.AddHours(removalHours));
        var otherOnly = HormoneEstimator.Run(request, [other]);
        var result = HormoneEstimator.Run(request, [removal, other, dose]);

        Assert.Empty(result.DoseDiagnostics);
        var applied = Assert.Single(result.AppliedParameters, entry => entry.LogId == dose.Id);
        Assert.Equal(deliveryHours, applied.ImplantReleaseHours);
        Assert.Equal(50d / 24, applied.ImplantInputMgPerHour);
        var at = Start.AddHours(26);
        const double elimination = .41;
        var expected = 50d / 24 * (1 - Math.Exp(-elimination * deliveryHours)) / elimination
            * Math.Exp(-elimination * (26 - deliveryHours)) * 1e6 / 140;
        Assert.Equal(expected, result.At(at).Exogenous - otherOnly.At(at).Exogenous, 8);
    }

    [Fact]
    public void Implant_RemovalAfterCutoffDoesNotChangeTheForecast()
    {
        var dose = InsertImplant("E2", 50);
        var removal = RemoveImplant(dose, Start.AddHours(12));
        var cutoff = Start.AddHours(6);
        var request = Request() with { ParameterSetId = "Kira", AsOf = cutoff };
        var at = Start.AddHours(24);
        var expected = HormoneEstimator.Run(request, [dose]).At(at);

        Assert.Equal(expected, HormoneEstimator.Run(request, [dose, removal]).At(at));
        Assert.True(HormoneEstimator.Run(request with { AsOf = at }, [dose, removal]).At(at).Exogenous < expected.Exogenous);
    }

    [Fact]
    public void Implant_ReportsMissingOrUnreliableInputsWithoutModelingThem()
    {
        var request = Request() with { ParameterSetId = "Kira", Baseline = 0 };
        var dose = InsertImplant("E2", 50);
        var dateOnly = RemoveImplant(dose, Start.AddDays(1));
        dateOnly.Time = null;
        var cases = new (MedicationLog[] Logs, DoseIssue Expected)[]
        {
            ([InsertImplant("E2", null)], DoseIssue.UnknownOrEstimatedMass),
            ([dose, dateOnly], DoseIssue.MissingOrInvalidWearInterval),
            ([dose, RemoveImplant(dose, Start.AddHours(6)), RemoveImplant(dose, Start.AddHours(12))],
                DoseIssue.MissingOrInvalidWearInterval),
        };
        foreach (var (logs, expected) in cases)
        {
            var result = HormoneEstimator.Run(request, logs);
            Assert.Equal(expected, Assert.Single(result.DoseDiagnostics).Issue);
            Assert.Empty(result.AppliedParameters);
            Assert.True(result.At(Start.AddDays(2)).HasIncompleteHistory);
        }
    }

    [Theory]
    [InlineData(0, "h")]
    [InlineData(-1, "h")]
    [InlineData(1, "mg")]
    public void Implant_RejectsInvalidReleaseOverrideForTheSelectedAlgorithm(int value, string unit)
    {
        var request = Request() with { ParameterSetId = "Kira" };
        var dose = InsertImplant("E2", 50);
        dose.EstimationInputs.Add(new("external", "ImplantReleaseHours", 1, "h"));
        Assert.Equal(180 * 24, Assert.Single(HormoneEstimator.Run(request, [dose]).AppliedParameters).ImplantReleaseHours);

        dose.EstimationInputs.Add(new(request.Model.ToString(), "ImplantReleaseHours", value, unit));
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request, [dose]));
    }

    [Fact]
    public void NasalAndImplant_DoNotFallbackInOtherParameterSets()
    {
        var nasal = Direct(Intranasal, "E2", .3m);
        var implant = InsertImplant("E2", 50);
        var result = HormoneEstimator.Run(Request() with { ParameterSetId = "Recorder" }, [nasal, implant]);

        Assert.Empty(result.AppliedParameters);
        Assert.Equal(2, result.DoseDiagnostics.Length);
        Assert.All(result.DoseDiagnostics, diagnostic => Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, diagnostic.Issue));
    }

    private MedicationLog InsertImplant(string code, decimal? loadMg)
    {
        var dose = Log(Implant, Start);
        dose.RecordAdministration(new()
        {
            Route = Implant, Device = new(code, code, loadMg), Unit = MedicationDoseUnit.Implant, Quantity = 1,
        });
        return dose;
    }

    private MedicationLog RemoveImplant(MedicationLog implant, DateTimeOffset at)
    {
        var removal = Log(Implant, at);
        removal.EventType = MedicationEventType.ImplantRemoved;
        removal.StartEventId = implant.Id;
        return removal;
    }

    [Theory]
    [InlineData(CalibrationMethod.Mipd)]
    [InlineData(CalibrationMethod.HybridMipd)]
    [InlineData(CalibrationMethod.Ekf)]
    [InlineData(CalibrationMethod.OuKalman)]
    [InlineData(CalibrationMethod.FullBayes)]
    [InlineData(CalibrationMethod.Mcmc)]
    public void Personalization_RespectsAvailabilityAndIsRepeatable(CalibrationMethod method)
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var request = Request() with { Baseline = 10, Calibration = method,
            CalibrationOptions = new() { History = CalibrationHistory.Forward } };
        var at = Start.AddHours(24);
        var issued = at.AddHours(3);
        var report = Report(at, issued, 400);
        var population = HormoneEstimator.Run(Request(), [dose]);
        var result = HormoneEstimator.Run(request, [dose], [report]);
        Assert.Equal(CalibrationStatus.Personalized, result.CalibrationStatus);
        Assert.Equal(population.At(at).Exogenous, result.At(at).Exogenous);
        Assert.True(result.At(issued).Exogenous > population.At(issued).Exogenous);
        Assert.Equal(result.At(issued), HormoneEstimator.Run(request, [dose], [report]).At(issued));
        Assert.Empty(result.CalibrationAt(at).Estimates);
        var amplitude = Assert.Single(result.Calibration.Estimates);
        if (method is CalibrationMethod.Mcmc or CalibrationMethod.FullBayes)
        {
            Assert.True(result.Calibration.Converged);
            Assert.True(amplitude.Lower < amplitude.Multiplier && amplitude.Upper > amplitude.Multiplier);
        }
    }

    [Fact]
    public void Personalization_ValidatesBudgetCancellationAndFallback()
    {
        var request = Request() with { Baseline = 10, Calibration = CalibrationMethod.Mcmc,
            CalibrationOptions = new() { Mcmc = new() { MaxEvaluations = 128 } } };
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request, []));
        Assert.Throws<OperationCanceledException>(() => HormoneEstimator.Run(request, [], cancellationToken: new(true)));
        var options = new CalibrationOptions { Parameters = FitParameters.All };
        request = request with { CalibrationOptions = options, Calibration = CalibrationMethod.OuKalman };
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Run(request, []));
        request = request with { Calibration = CalibrationMethod.Mipd };
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var report = Report(Start.AddHours(24), Start.AddHours(25), 400);
        var result = HormoneEstimator.Run(request, [dose], [report]);
        Assert.Equal(CalibrationStatus.Degraded, result.CalibrationStatus);
        Assert.True(result.Amplitude > 1);
        Assert.NotNull(result.Calibration.FallbackReason);
        Assert.Throws<InvalidOperationException>(() => HormoneEstimator.Run(request with
            { CalibrationOptions = options with { Fallback = FitFallback.Reject } }, [dose], [report]));
        var population = HormoneEstimator.Run(request with
            { CalibrationOptions = options with { Fallback = FitFallback.Population } }, [dose], [report]);
        Assert.Equal(1, population.Amplitude);
    }

    [Fact]
    public void Personalization_ResolvesGenericSettingsAndFitsKinetics()
    {
        var preference = new EstimationPreference
        {
            ProfileId = _profileId, TargetId = "Estradiol", AlgorithmId = "DualDepot", ParameterSetId = "HRTDB",
            MarkerId = _markerId, CalibrationMethodId = "Mipd",
            Settings = [new() { Name = "Baseline", DecimalValue = 10 }, new() { Name = "Parameters", TextValue = "All" },
                new() { Name = "Mipd.Iterations", DecimalValue = 40 }],
        };
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var reports = new[] { Report(Start.AddHours(12), Start.AddHours(13), 110),
            Report(Start.AddHours(48), Start.AddHours(49), 440), Report(Start.AddHours(120), Start.AddHours(121), 180) };
        var input = new ConcentrationInput(Start.AddDays(7), 70, [dose], reports);
        var result = HormoneEstimator.Engine.Run(preference, input);
        Assert.Equal(3, result.Calibration.Estimates.Length);
        Assert.Contains(result.Calibration.Estimates, p => p.Parameter == "Clearance" && p.Multiplier != 1);
        Assert.Equal(40, result.Request.CalibrationOptions.Mipd.Iterations);
        preference.Settings.Add(new() { Name = "CpaInteraction.ApplyCpaInhibitionToEstradiol", BooleanValue = true });
        preference.Settings.Add(new() { Name = "CpaInteraction.HalfMaxNgPerMl", DecimalValue = 25, Unit = "ng/mL" });
        var configured = HormoneEstimator.Engine.Run(preference, input);
        var cpa = HormoneEstimator.Run(Request(EstimationTarget.CyproteroneAcetate) with
            { AsOf = input.AsOf, LabMarkerId = null }, [Direct(Oral, "CPA", 10)]);
        var at = Start.AddHours(24);
        var level = cpa.At(at).Exogenous;
        Assert.Equal(result.At(at), configured.At(at));
        Assert.Equal(result.At(at).Exogenous / (1 - .2 * level / (25 + level)),
            configured.WithCpaAt(cpa, at).Estradiol.Exogenous, 8);
        preference.Settings.Add(new() { Name = "History", TextValue = "Unknown" });
        Assert.Throws<ArgumentException>(() => HormoneEstimator.Engine.Run(preference, input));
    }

    [Theory]
    [InlineData(RouteStrategy.Independent)]
    [InlineData(RouteStrategy.Isolated)]
    public void RouteCalibration_DoesNotTransferToUnobservedRoute(RouteStrategy strategy)
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var oral = Direct(Oral, "E2", 1, Start.AddHours(72));
        var report = Report(Start.AddHours(24), Start.AddHours(25), 400);
        var request = Request() with { Calibration = CalibrationMethod.Mipd, Baseline = 10,
            CalibrationOptions = new() { Routes = strategy } };
        var both = HormoneEstimator.Run(request, [dose, oral], [report]);
        var at = Start.AddHours(74);
        var reference = HormoneEstimator.Run(request, [dose], [report]).At(at).Exogenous +
            HormoneEstimator.Run(Request(), [oral]).At(at).Exogenous;
        Assert.Equal(reference, both.At(at).Exogenous, 8);
        Assert.Equal(IntramuscularInjection, Assert.Single(both.Calibration.Estimates).Route);
    }

    [Fact]
    public void Interaction_IsOptInAndPreservesBaseline()
    {
        var at = Start.AddHours(24);
        var request = Request() with { Baseline = 10, Calibration = CalibrationMethod.Amplitude };
        var e2 = HormoneEstimator.Run(request, [Direct(IntramuscularInjection, "EV", 5)], [Report(at, at.AddHours(1), 400)]);
        var cpa = HormoneEstimator.Run(Request(EstimationTarget.CyproteroneAcetate) with { LabMarkerId = null },
            [Direct(Oral, "CPA", 10)]);
        Assert.Equal((e2.At(at), cpa.At(at)), e2.WithCpaAt(cpa, at, new()));
        var pair = e2.WithCpaAt(cpa, at, new() { ApplyEstradiolAmplitudeToCpa = true, ApplyCpaInhibitionToEstradiol = true });
        Assert.True(pair.Estradiol.Exogenous > e2.At(at).Exogenous);
        Assert.Equal(pair.Estradiol.Exogenous + 10, pair.Estradiol.Total);
        Assert.Equal(cpa.At(at).Exogenous * e2.Amplitude, pair.Cpa.Exogenous);
    }

    [Fact]
    public void Isolation_ReportsMixedSamplesAndProfileKeepsItsRequest()
    {
        var sample = Start.AddHours(24);
        var injection = Direct(IntramuscularInjection, "EV", 5);
        var oral = Direct(Oral, "E2", 2, sample.AddHours(-2));
        var report = Report(sample, sample.AddHours(3), 420);
        var request = Request() with { Baseline = 10, Calibration = CalibrationMethod.Mipd,
            CalibrationOptions = new() { Routes = RouteStrategy.Isolated, IsolationFraction = 1 } };
        var result = HormoneEstimator.Run(request, [injection, oral], [report]);
        Assert.Equal(LabDisposition.MixedRouteExposure, Assert.Single(result.LabDiagnostics).Disposition);
        Assert.Equal(CalibrationStatus.NoInformativeSamples, result.CalibrationStatus);
        var profile = request with { Calibration = CalibrationMethod.Profile,
            CalibrationOptions = new() { Parameters = FitParameters.AmplitudeAbsorption } };
        var fitted = HormoneEstimator.Run(profile, [injection], [report]);
        Assert.Equal(profile, fitted.Request);
        Assert.Equal(CalibrationStatus.AbsorptionNotIdentifiable, fitted.CalibrationStatus);
    }

    [Fact]
    public void OuFilter_RevertsAndWaitsForReview()
    {
        var sample = Start.AddHours(24);
        var review = sample.AddHours(6);
        var report = Report(sample, sample.AddHours(1), 410);
        report.Items.Single().ReviewedAt = review;
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var request = Request() with { Baseline = 10, Calibration = CalibrationMethod.OuKalman,
            CalibrationOptions = new() { History = CalibrationHistory.Forward, OuKalman = new() { MemoryDays = 1 } } };
        var result = HormoneEstimator.Run(request, [dose], [report]);
        var population = HormoneEstimator.Run(Request(), [dose]);
        double Ratio(DateTimeOffset at) => result.At(at).Exogenous / population.At(at).Exogenous;
        Assert.Equal(1, Ratio(review.AddTicks(-1)));
        Assert.True(Ratio(review) > Ratio(review.AddDays(3)));
        Assert.True(Ratio(review.AddDays(3)) > 1);
    }

    [Theory]
    [InlineData(CalibrationMethod.Ekf)]
    [InlineData(CalibrationMethod.OuKalman)]
    public void FirstFilterUpdate_MatchesScalarGaussianPosterior(CalibrationMethod method)
    {
        var dose = Direct(IntramuscularInjection, "EV", 5);
        var at = Start.AddHours(24);
        var reference = HormoneEstimator.Run(Request(), [dose]).At(at).Exogenous;
        var request = Request() with { Baseline = 12, Calibration = method,
            CalibrationOptions = new() { PriorLogSd = .4, LogResidualScale = .2 } };
        var report = Report(at, at.AddHours(2), (decimal)(12 + reference * 1.6));
        var result = HormoneEstimator.Run(request, [dose], [report]);
        var gain = .16 / (.16 + .04);
        Assert.Equal(Math.Pow(1.6, gain), result.Amplitude, 8);
    }

    private EstimationRequest Request(EstimationTarget hormone = EstimationTarget.Estradiol) =>
        new(_profileId, hormone, Start.AddDays(28), 70, EstimationModel.DualDepot, CalibrationMethod.None, _markerId);

    private Medication Product(string code) =>
        new() { ProfileId = _profileId, SubstanceCode = code, GenericName = code };

    private MedicationLog Direct(RouteOfAdministration route, string code, decimal mass, DateTimeOffset? at = null)
    {
        var dose = Log(route, at ?? Start);
        dose.CaptureDirectDose([new IngredientAmount(code, code, mass)]);
        return dose;
    }

    private MedicationLog ProductDose(Medication product, RouteOfAdministration route, decimal? mass, DateTimeOffset? at = null)
    {
        var dose = Log(route, at ?? Start);
        dose.MedicationId = product.Id;
        dose.Dose = mass;
        dose.DoseUnit = mass.HasValue ? MedicationDoseUnit.Mg : null;
        dose.IsDoseUnknown = !mass.HasValue;
        dose.CaptureDose(product);
        return dose;
    }

    private MedicationLog Patch(Medication product, DateTimeOffset at)
    {
        var dose = Log(TransdermalPatch, at);
        dose.EventType = MedicationEventType.PatchApplied;
        dose.MedicationId = product.Id;
        dose.Dose = 1;
        dose.DoseUnit = MedicationDoseUnit.Patch;
        dose.CaptureDose(product);
        return dose;
    }

    private MedicationLog Removal(MedicationLog patch, DateTimeOffset at)
    {
        var removal = Log(TransdermalPatch, at);
        removal.EventType = MedicationEventType.PatchRemoved;
        removal.StartEventId = patch.Id;
        removal.MedicationId = patch.MedicationId;
        return removal;
    }

    private MedicationLog Log(RouteOfAdministration route, DateTimeOffset at) => new()
    {
        ProfileId = _profileId, Route = route, Date = DateOnly.FromDateTime(at.UtcDateTime),
        Time = TimeOnly.FromDateTime(at.UtcDateTime), CreatedAt = at,
    };

    private LabReport Report(DateTimeOffset collected, DateTimeOffset issued, decimal value, LabUnit unit = LabUnit.PgPerMl)
    {
        var report = new LabReport
        {
            ProfileId = _profileId, CreatedAt = issued, CollectionDate = DateOnly.FromDateTime(collected.UtcDateTime),
            CollectionTime = TimeOnly.FromDateTime(collected.UtcDateTime), ReportDate = DateOnly.FromDateTime(issued.UtcDateTime),
            ReportTime = TimeOnly.FromDateTime(issued.UtcDateTime),
        };
        report.Items.Add(new LabItem { ReportId = report.Id, CreatedAt = issued, MarkerId = _markerId, Unit = unit, Value = value });
        return report;
    }

    private static double Chain(double hour, double a, double b, double c) => a * b *
        (Math.Exp(-a * hour) / ((b - a) * (c - a)) + Math.Exp(-b * hour) / ((a - b) * (c - b))
        + Math.Exp(-c * hour) / ((a - c) * (b - c)));

    private static double Bateman(double hour, double absorption, double elimination) =>
        absorption * (Math.Exp(-absorption * hour) - Math.Exp(-elimination * hour)) / (elimination - absorption);
}
