using HRTDB.Catalog;
using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Domain.UnitConversion;
using HRTDB.Estimation;

using static HRTDB.Domain.Enums.RouteOfAdministration;

namespace HRTDB.Domain.Tests.Estimation;

public sealed class EstimationTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly Guid _profileId = Guid.NewGuid();
    private readonly Guid _markerId = Guid.NewGuid();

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
        var result = HormoneEstimator.Run(Request(Hormone.Testosterone), [Direct(IntramuscularInjection, code, mg)]);

        Assert.Equal(LabUnit.NgPerDl, result.Unit);
        Assert.Equal(expected, result.At(Start.AddHours(hour)).Exogenous, 7);
    }

    [Fact]
    public void SingleDepot_ChangesOnlyDepotShape_AndKeepsIndependentRouteCoverage()
    {
        var dose = Direct(IntramuscularInjection, "TC", 100);
        var request = Request(Hormone.Testosterone);
        var dual = HormoneEstimator.Run(request, [dose]);
        var single = HormoneEstimator.Run(request with { Model = EstimationModel.SingleDepot }, [dose]);
        var at = Start.AddHours(72);

        Assert.Empty(single.DoseDiagnostics);
        Assert.InRange(single.At(at).Exogenous, 100, dual.At(at).Exogenous - 30);
        Assert.Equal(ParameterCatalog.Version, single.ParameterVersion);
        Assert.NotEqual(dual.Request.Model, single.Request.Model);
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
    }

    [Fact]
    public void Patch_MissingLabeledRate_LeavesPartialCurveRatherThanUsingTotalLoad()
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
        patch.PlannedWearHours = 24;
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
    public void Sublingual_HoldTime_ChangesTheMucosalBranch()
    {
        var dose = Direct(Sublingual, "E2", 1);
        dose.SublingualDurationMinutes = 2;
        var quick = HormoneEstimator.Run(Request(), [dose]);
        dose.SublingualDurationMinutes = 10;
        var standard = HormoneEstimator.Run(Request(), [dose]);

        Assert.InRange(standard.At(Start.AddHours(1)).Exogenous / quick.At(Start.AddHours(1)).Exogenous, 4, 10);
    }

    [Fact]
    public void OralTestosterone_UsesLagForTlando_AndRejectsOtherFormulations()
    {
        var tlandoProduct = Product("TU");
        tlandoProduct.BrandName = "TLANDO";
        tlandoProduct.CompoundInfo = new() { Ingredients = [new("Testosterone undecanoate", "TU", 112.5m, MedicationDoseUnit.Capsule)] };
        var tlando = ProductDose(tlandoProduct, Oral, 225);
        var andriol = ProductDose(BuiltInMedicationCatalog.Find("andriol-testocaps-40-mg")!.CreateMedication(_profileId), Oral, 40);
        var request = Request(Hormone.Testosterone);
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
        log.AdministrationSite = "Upper arm";
        var request = Request() with { Model = EstimationModel.DualDepotWithLayeredGel };
        var unwashed = HormoneEstimator.Run(request, [log]);
        Assert.Equal(DoseIssue.DefaultGelAreaUsed, Assert.Single(unwashed.DoseDiagnostics).Issue);

        log.GelAreaCm2 = 750;
        log.GelWashAfterHours = 1;
        var washed = HormoneEstimator.Run(request, [log]);
        var switchNotAllowed = HormoneEstimator.Run(Request(), [log]);
        var after = Start.AddHours(4);

        Assert.Equal(unwashed.At(Start.AddHours(1)), washed.At(Start.AddHours(1)));
        Assert.Empty(washed.DoseDiagnostics);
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
        log.AdministrationSite = "Arm";
        var result = HormoneEstimator.Run(Request() with { Model = EstimationModel.DualDepotWithLayeredGel }, [log]);

        Assert.Equal(DoseIssue.UnsupportedPreparationOrRoute, Assert.Single(result.DoseDiagnostics).Issue);
    }

    [Fact]
    public void TestosteroneGel_UsesLabelFormulationFromCatalog()
    {
        var product = BuiltInMedicationCatalog.Find("androgel-pump-1-62-percent")!.CreateMedication(_profileId);
        var log = ProductDose(product, TransdermalGel, 40.5m);
        log.AdministrationSite = "Shoulder";
        var result = HormoneEstimator.Run(Request(Hormone.Testosterone), [log]);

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
        var request = Request(Hormone.Testosterone);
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
        Assert.Equal(1, result.DepotAbsorption);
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
        Assert.Equal(1.25, fitted.Amplitude, 4);
        Assert.Equal(1.5, fitted.DepotAbsorption, 4);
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
        var excluded = Report(collected, issued, 200);
        excluded.Items[0].CalibrationReview = CalibrationReview.Excluded;
        var saliva = Report(collected, issued, 200);
        saliva.Specimen = "Saliva";
        var mismatched = Report(collected, issued, 200);
        mismatched.Items[0].ReportId = Guid.NewGuid();
        var request = Request() with { Calibration = CalibrationMethod.Amplitude, Baseline = 10 };

        var result = HormoneEstimator.Run(request, [Direct(IntramuscularInjection, "EV", 5)],
            [censored, dateOnly, unissued, excluded, saliva, mismatched]);

        Assert.Equal(CalibrationStatus.NoInformativeSamples, result.CalibrationStatus);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == censored.Items[0].Id && sample.Disposition == LabDisposition.NonQuantitativeResult);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == dateOnly.Items[0].Id && sample.Disposition == LabDisposition.UnknownCollectionTime);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == unissued.Items[0].Id && sample.Disposition == LabDisposition.UnknownOrInvalidReportTime);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == excluded.Items[0].Id && sample.Disposition == LabDisposition.ExcludedByReview);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == saliva.Items[0].Id && sample.Disposition == LabDisposition.UnsupportedSpecimen);
        Assert.Contains(result.LabDiagnostics, sample => sample.ItemId == mismatched.Items[0].Id && sample.Disposition == LabDisposition.MismatchedReport);
    }

    private EstimationRequest Request(Hormone hormone = Hormone.Estradiol) =>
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
}
