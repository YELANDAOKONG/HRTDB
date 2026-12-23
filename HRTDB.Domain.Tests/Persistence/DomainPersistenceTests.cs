using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Entities;
using MedicationLogEntity = HRTDB.Entities.Entities.MedicationLog;

namespace HRTDB.Domain.Tests.Persistence;

public sealed class DomainPersistenceTests
{
    [Fact]
    public void Model_ConcreteTrackedDomainTypes_HaveDirectMappingOrExplicitLogConversion()
    {
        using var db = CreateContext();
        var types = typeof(TrackedRecord).Assembly.GetExportedTypes()
            .Where(type => !type.IsAbstract && typeof(TrackedRecord).IsAssignableFrom(type));

        foreach (var type in types)
        {
            var mappedType = type == typeof(MedicationLog) ? typeof(MedicationLogEntity) : type;
            Assert.True(db.Model.FindEntityType(mappedType) is not null, $"Missing mapping for {type.Name}.");
        }

        Assert.Null(db.Model.FindEntityType(typeof(MedicationLog)));
    }

    [Fact]
    public async Task SaveChangesAsync_DomainRecords_RoundTripWithTheirRelationships()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();

        var now = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);
        var date = DateOnly.FromDateTime(now.UtcDateTime);
        var product = MedicationCatalog.Find("E2")!.CreateMedication();
        var profile = new Profile { DisplayName = "Sample profile", DateOfBirth = new DateOnly(1990, 1, 1) };
        var body = new BodyMeasurementRecord { Date = date, Height = 170, HeightUnit = LengthUnit.Centimeter };
        var general = new GeneralMeasurementRecord
        {
            Date = date, Type = GeneralMeasurementType.HeartRate, Value = 70, Unit = GeneralMeasurementUnit.BeatsPerMinute,
        };
        var journal = new JournalRecord { Date = date, MoodScore = 0.5 };
        var marker = new LabMarker { Code = "TEST", DisplayName = "Sample marker", DefaultUnit = LabUnit.PgPerMl };
        var item = new LabItem { MarkerId = marker.Id, Value = 40, Unit = LabUnit.PgPerMl, CalibrationReview = CalibrationReview.Reviewed };
        var report = new LabReport { CollectionDate = date, Items = [item] };
        var plan = new MedicationPlan
        {
            Name = "Sample plan", StartsOn = date,
            Doses = [new PlanDose { MedicationId = product.Id, LocalTime = new TimeOnly(8, 0), Quantity = 1, Unit = MedicationDoseUnit.Tablet }],
        };
        var scheduledDose = Assert.Single(plan.OccurrencesOn(date));
        var plannedLog = new MedicationLog { Date = date, Status = MedicationStatus.Skipped };
        plannedLog.LinkSchedule(scheduledDose);
        var lot = new InventoryLot { MedicationId = product.Id, BatchNumber = "Sample lot", Unit = MedicationDoseUnit.Tablet };
        lot.Record(new StockEntry(Guid.NewGuid(), now, StockAction.Receipt, 10));
        var medical = new MedicalEvent { Title = "Sample event", Date = date };
        var symptom = new SymptomDefinition { Name = "Sample symptom" };
        var symptomRecord = new SymptomRecord { SymptomDefinitionId = symptom.Id, JournalRecordId = journal.Id, StartedAt = now };
        var file = new Attachment { MedicalEventId = medical.Id, FileName = "sample.bin", Content = [1] };
        var model = new PersonalPkModel
        {
            ModelName = "Sample model", ModelVersion = "1", MedicationId = product.Id, MarkerId = marker.Id,
            Parameters = [new PkParameter { Name = "rate", Value = 1, Unit = "1/h" }],
            Observations = [new PkObservation { LabItemId = item.Id, CollectedAt = now, Observed = 40, Predicted = 35, Unit = "pg/mL" }],
        };

        db.AddRange(product, profile, body, general, journal, marker, report, plan, lot, medical, symptom, symptomRecord, file, model);
        db.MedicationLogs.Add(MedicationLogEntity.FromDomain(plannedLog));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(product.SubstanceCode, (await db.Medications.SingleAsync()).SubstanceCode);
        Assert.Equal(profile.DisplayName, (await db.Profiles.SingleAsync()).DisplayName);
        Assert.Equal(body.Height, (await db.BodyMeasurementRecords.SingleAsync()).Height);
        Assert.Equal(general.Unit, (await db.GeneralMeasurementRecords.SingleAsync()).Unit);
        Assert.Equal(journal.MoodScore, (await db.JournalRecords.SingleAsync()).MoodScore);
        Assert.Equal(marker.Id, (await db.LabMarkers.SingleAsync(row => row.Code == marker.Code)).Id);
        Assert.True(await db.LabMarkers.AnyAsync(row => row.IsBuiltIn && row.Code == "E2"));
        var storedItem = Assert.Single((await db.LabReports.Include(row => row.Items).SingleAsync()).Items);
        Assert.Equal(report.Id, storedItem.ReportId);
        Assert.Equal(marker.Id, storedItem.MarkerId);
        Assert.NotNull(storedItem.ReviewedAt);
        Assert.Equal(product.Id, Assert.Single((await db.MedicationPlans.SingleAsync()).OccurrencesOn(date)).MedicationId);
        var storedLog = (await db.MedicationLogs.SingleAsync()).ToDomain();
        Assert.Equal(scheduledDose.PlanDoseId, storedLog.PlanDoseId);
        Assert.Equal(scheduledDose.ScheduledAt, storedLog.ScheduledAt);
        Assert.Equal(scheduledDose.Quantity, storedLog.ScheduledDose);
        Assert.Equal(10m, (await db.InventoryLots.SingleAsync()).Remaining);
        Assert.Equal(medical.Title, (await db.MedicalEvents.SingleAsync()).Title);
        Assert.Equal(symptom.Name, (await db.SymptomDefinitions.SingleAsync()).Name);
        Assert.Equal(journal.Id, (await db.SymptomRecords.SingleAsync()).JournalRecordId);
        Assert.Equal(file.Content, (await db.Attachments.SingleAsync()).Content);
        var storedModel = await db.PersonalPkModels.SingleAsync();
        Assert.Equal(model.Id, Assert.Single(storedModel.Parameters).ModelId);
        Assert.Equal(item.Id, Assert.Single(storedModel.Observations).LabItemId);
    }

    [Fact]
    public async Task SaveChangesAsync_ConvertedMedicationLog_PreservesHistoricalSnapshot()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var product = new Medication { GenericName = "Original product", SubstanceCode = "E2" };
        var log = new MedicationLog
        {
            MedicationId = product.Id, Date = new DateOnly(2026, 12, 24),
            Time = new TimeOnly(8, 0), TimeZoneId = "UTC", SourceApp = "Test", ExternalId = "Sample log",
            Dose = 1m, DoseUnit = MedicationDoseUnit.Mg, Notes = "Original event",
        };
        log.CaptureDose(product);
        product.GenericName = "Renamed product";
        var row = MedicationLogEntity.FromDomain(log);

        Assert.Equal(JsonConvert.SerializeObject(log, HrtDbJsonSettings.Default),
            JsonConvert.SerializeObject(row.ToDomain(), HrtDbJsonSettings.Default));
        db.AddRange(product, row);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var stored = (await db.MedicationLogs.SingleAsync()).ToDomain();
        Assert.Equal(log.Id, stored.Id);
        Assert.Equal(log.ExternalId, stored.ExternalId);
        Assert.Equal(log.Time, stored.Time);
        var snapshot = Assert.IsType<DoseSnapshot>(stored.Snapshot);
        Assert.Equal("Original product", snapshot.GenericName);
        Assert.Equal(log.Dose, snapshot.Quantity);
    }

    [Theory]
    [InlineData(MedicationEventType.PatchApplied, MedicationEventType.PatchRemoved, RouteOfAdministration.TransdermalPatch, MedicationDoseUnit.Patch)]
    [InlineData(MedicationEventType.ImplantInserted, MedicationEventType.ImplantRemoved, RouteOfAdministration.Implant, MedicationDoseUnit.Implant)]
    public async Task SaveChangesAsync_ConvertedDeviceEvents_PersistPairedStartAndRemoval(
        MedicationEventType startType, MedicationEventType removalType, RouteOfAdministration route, MedicationDoseUnit unit)
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var product = new Medication { GenericName = "Sample device" };
        var start = new MedicationLog
        {
            MedicationId = product.Id, Date = new DateOnly(2026, 12, 23),
            EventType = startType, Route = route, Dose = 1, DoseUnit = unit,
        };
        var removal = new MedicationLog
        {
            MedicationId = product.Id, Date = start.Date.AddDays(1),
            EventType = removalType, Route = route, StartEventId = start.Id,
        };
        db.AddRange(product, MedicationLogEntity.FromDomain(removal), MedicationLogEntity.FromDomain(start));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var stored = await db.MedicationLogs.Include(row => row.StartEvent).SingleAsync(row => row.Id == removal.Id);
        Assert.Equal(startType, stored.StartType);
        Assert.Equal(start.Id, Assert.IsType<MedicationLogEntity>(stored.StartEvent).Id);
        Assert.Equal(removalType, stored.ToDomain().EventType);
        Assert.Null(stored.Snapshot);

        db.ChangeTracker.Clear();
        var duplicate = new MedicationLog(removal) { Id = Guid.NewGuid() };
        db.MedicationLogs.Add(MedicationLogEntity.FromDomain(duplicate));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    private static HrtDbContext CreateContext() => new(new DbContextOptionsBuilder<HrtDbContext>()
        .UseSqlite("Data Source=:memory:;Foreign Keys=True").Options);
}
