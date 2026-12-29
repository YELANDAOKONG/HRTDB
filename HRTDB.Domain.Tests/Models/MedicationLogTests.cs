using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Domain.UnitConversion;

namespace HRTDB.Domain.Tests.Models;

public sealed class MedicationLogTests
{
    [Fact]
    public void CopyConstructor_DerivedLog_CopiesValuesWithoutCallingOverriddenSetters()
    {
        var source = new MedicationLog { MedicationId = Guid.NewGuid(), EventType = MedicationEventType.PatchRemoved };

        var copy = new LogWithGuardedSetters(source);

        Assert.Equal(source.MedicationId, copy.MedicationId);
        Assert.Equal(source.EventType, copy.EventType);
    }

    [Fact]
    public void CaptureDose_CorrectedQuantityAfterCatalogEdit_UsesOriginalFormulationAndConversion()
    {
        var formulation = new CompoundInfo
        {
            MlPerPump = 0.5m,
            Ingredients = [new("Original ingredient", "EV", 7.13m, MedicationDoseUnit.Ml)],
        };
        var product = new Medication { GenericName = "Original gel", CompoundInfo = formulation };
        var log = new MedicationLog
        {
            MedicationId = product.Id,
            Status = MedicationStatus.Completed,
            Dose = 1m,
            DoseUnit = MedicationDoseUnit.Pumps,
        };
        log.CaptureDose(product);
        var original = Assert.IsType<DoseSnapshot>(log.Snapshot);

        product.GenericName = "Replacement gel";
        product.CompoundInfo = new CompoundInfo
        {
            MlPerPump = 2m,
            Ingredients = [new("Replacement ingredient", "T", 1m, MedicationDoseUnit.Ml)],
        };
        log.Dose = 2m;
        log.CaptureDose(product);

        var corrected = Assert.IsType<DoseSnapshot>(log.Snapshot);
        Assert.Equal("Original gel", corrected.GenericName);
        Assert.Equal(formulation, corrected.Formulation);
        Assert.Equal(2m, corrected.Quantity);
        Assert.Equal(new IngredientDose("Original ingredient", "EV", 7.13m, new HormoneMass("E2", 356.5m, 272.38m), 5.4476m),
            Assert.Single(corrected.Ingredients));
        Assert.Equal(1m, original.Quantity);
        Assert.Equal(3.565m, Assert.Single(original.Ingredients).CompoundMassMg);
    }

    [Theory]
    [InlineData(MedicationStatus.Missed, MedicationEventType.Administration)]
    [InlineData(MedicationStatus.Skipped, MedicationEventType.Administration)]
    [InlineData(MedicationStatus.Deferred, MedicationEventType.Administration)]
    [InlineData(MedicationStatus.Cancelled, MedicationEventType.Administration)]
    [InlineData(MedicationStatus.Completed, MedicationEventType.PatchRemoved)]
    [InlineData(MedicationStatus.Completed, MedicationEventType.ImplantRemoved)]
    public void CaptureDose_NonCompletedOrRemovalEvent_ClearsExistingSnapshot(
        MedicationStatus status, MedicationEventType eventType)
    {
        var product = new Medication { SubstanceCode = "E2" };
        var log = new MedicationLog
        {
            MedicationId = product.Id, Status = MedicationStatus.Completed, Dose = 1m, DoseUnit = MedicationDoseUnit.Mg,
        };
        log.CaptureDose(product);
        Assert.NotNull(log.Snapshot);

        log.Status = status;
        log.EventType = eventType;
        log.CaptureDose(product);

        Assert.Null(log.Snapshot);
    }

    [Theory]
    [InlineData(MedicationEventType.PatchApplied, null, 50)]
    [InlineData(MedicationEventType.PatchApplied, 75, 75)]
    [InlineData(MedicationEventType.Administration, null, null)]
    public void CaptureDose_PatchReleaseRate_UsesProductDefaultOnlyForPatchApplicationWithoutOverride(
        MedicationEventType eventType, int? overrideRate, int? expectedRate)
    {
        var product = new Medication { PatchReleaseMcgPerDay = 50m };
        var log = new MedicationLog
        {
            MedicationId = product.Id,
            Status = MedicationStatus.Completed,
            EventType = eventType,
            Administration = new() { Patch = overrideRate.HasValue ? new(overrideRate) : null },
        };

        log.CaptureDose(product);

        Assert.Equal((decimal?)expectedRate, log.Administration.Patch?.ReleaseMcgPerDay);
        Assert.Equal(50m, Assert.IsType<DoseSnapshot>(log.Snapshot).PatchReleaseMcgPerDay);
    }

    [Fact]
    public void CaptureDose_MismatchedMedication_RejectsProduct()
    {
        var log = new MedicationLog { MedicationId = Guid.Empty };
        var product = new Medication { Id = Guid.Parse("69e045c6-b163-47ef-a326-3bfa24f0c629") };

        Assert.Throws<ArgumentException>(nameof(product), () => log.CaptureDose(product));
        Assert.Null(log.Snapshot);
    }

    [Fact]
    public void CaptureDirectDose_StrengthWithoutCompatibleQuantity_DoesNotInventConversion()
    {
        var log = new MedicationLog { Route = RouteOfAdministration.TransdermalGel };
        var formulation = new CompoundInfo
        {
            ContainerVolumeMl = 80,
            Ingredients = [new("Estradiol", "E2", 0.06m, MedicationDoseUnit.Gram, IsPercent: true)],
        };

        Assert.Throws<ArgumentException>(() => log.CaptureDirectDose(formulation, 1m, MedicationDoseUnit.Ml));
        Assert.Throws<ArgumentException>(() => log.CaptureDirectDose(formulation, 1m, MedicationDoseUnit.Pumps));
        Assert.Null(log.Snapshot);
    }

    [Fact]
    public void CaptureDirectDose_MassEntryWithInvalidOrMissingIngredients_IsRejected()
    {
        var log = new MedicationLog();

        Assert.Throws<ArgumentException>(() => log.CaptureDirectDose([]));
        Assert.Throws<ArgumentException>(() => log.CaptureDirectDose([new("Estradiol valerate", "EV", 0m)]));
        Assert.Throws<InvalidOperationException>(() => log.CaptureDose(null));
        Assert.Null(log.Snapshot);
    }

    [Fact]
    public void CaptureDirectDose_InventoryLotIsSet_RejectsDirectEntry()
    {
        var log = new MedicationLog { InventoryLotId = Guid.NewGuid() };

        Assert.Throws<InvalidOperationException>(() => log.CaptureDirectDose([new("Sample ingredient", null, 1m)]));
        Assert.Null(log.Snapshot);
    }

    [Fact]
    public void CaptureDirectDose_DirectSnapshotCannotSilentlyBecomeAPlanOutcome()
    {
        var log = new MedicationLog();
        log.CaptureDirectDose([new("Estradiol valerate", "EV", 2m)]);
        var scheduled = new ScheduledDose(Guid.NewGuid(), DateTimeOffset.UtcNow,
            new() { MedicationId = Guid.NewGuid(), Quantity = 1m, Unit = MedicationDoseUnit.Tablet });

        Assert.Throws<ArgumentException>(nameof(scheduled), () => log.LinkSchedule(scheduled));
        Assert.Null(log.MedicationId);
        Assert.Null(log.PlanDoseId);
    }

    [Fact]
    public void LinkSchedule_ScheduledQuantity_DoesNotBecomeAdministeredDose()
    {
        var scheduled = new ScheduledDose(
            PlanDoseId: Guid.NewGuid(),
            ScheduledAt: new DateTimeOffset(2025, 1, 6, 8, 0, 0, TimeSpan.Zero),
            Dose: new() { MedicationId = Guid.NewGuid(), Quantity = 2.5m, Unit = MedicationDoseUnit.Mg });
        var log = new MedicationLog { Status = MedicationStatus.Deferred };

        log.LinkSchedule(scheduled);

        Assert.Equal(scheduled.Dose.MedicationId, log.MedicationId);
        Assert.Equal(scheduled.PlanDoseId, log.PlanDoseId);
        Assert.Equal(scheduled.ScheduledAt, log.ScheduledAt);
        Assert.Equal(2.5m, log.PlannedDose!.Quantity);
        Assert.Equal(MedicationDoseUnit.Mg, log.PlannedDose!.Unit);
        Assert.Equal(RouteOfAdministration.Oral, log.Route);
        Assert.Equal(MedicationStatus.Deferred, log.Status);
        Assert.Null(log.Dose);
        Assert.Null(log.DoseUnit);
        Assert.Null(log.Snapshot);
    }

    [Fact]
    public void LinkSchedule_MismatchedMedication_RejectsOccurrence()
    {
        var medicationId = Guid.Parse("c3e5d9cd-1cf0-4deb-9faf-db0e62db92c8");
        var log = new MedicationLog { MedicationId = medicationId };
        var scheduled = new ScheduledDose(Guid.NewGuid(), new DateTimeOffset(2025, 1, 6, 8, 0, 0, TimeSpan.Zero),
            new() { MedicationId = Guid.Empty, Quantity = 1m, Unit = MedicationDoseUnit.Mg });

        Assert.Throws<ArgumentException>(nameof(scheduled), () => log.LinkSchedule(scheduled));
        Assert.Equal(medicationId, log.MedicationId);
        Assert.Null(log.PlanDoseId);
    }

    private sealed class LogWithGuardedSetters(MedicationLog source) : MedicationLog(source)
    {
        public override Guid? MedicationId
        {
            get => base.MedicationId;
            set => throw new InvalidOperationException("The copy constructor must not invoke this setter.");
        }

        public override MedicationEventType EventType
        {
            get => base.EventType;
            set => throw new InvalidOperationException("The copy constructor must not invoke this setter.");
        }
    }
}
