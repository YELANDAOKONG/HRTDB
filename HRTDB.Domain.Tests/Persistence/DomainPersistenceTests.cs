using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

using HRTDB.Catalog;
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
    public void Model_TemporalColumns_DoNotStoreTimeZones()
    {
        using var db = CreateContext();

        Assert.DoesNotContain(db.Model.GetEntityTypes().SelectMany(type => type.GetProperties()),
            property => property.Name is "TimeZoneId" or "LocalTime");
        Assert.NotNull(db.Model.FindEntityType(typeof(PlanDose))!.FindProperty(nameof(PlanDose.UtcTime)));
    }

    [Fact]
    public async Task SaveChangesAsync_DomainRecords_RoundTripWithTheirRelationships()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();

        var now = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);
        var offsetTime = now.ToOffset(TimeSpan.FromHours(-5));
        var date = DateOnly.FromDateTime(now.UtcDateTime);
        Assert.Empty(await db.Medications.ToListAsync());
        var profile = new Profile { DisplayName = "Sample profile", DateOfBirth = new DateOnly(1990, 1, 1) };
        var product = BuiltInMedicationCatalog.Find("estrofem-2-mg")!.CreateMedication(profile.Id);
        var body = new BodyMeasurementRecord
        {
            ProfileId = profile.Id, Date = date, Height = 170, HeightUnit = LengthUnit.Centimeter,
            Bust = 90, BustUnit = LengthUnit.Centimeter, Underbust = 30, UnderbustUnit = LengthUnit.Inch,
            Waist = 68, WaistUnit = LengthUnit.Centimeter, Hips = 37, HipsUnit = LengthUnit.Inch,
        };
        var general = new GeneralMeasurementRecord
        {
            ProfileId = profile.Id, Date = date, Type = GeneralMeasurementType.HeartRate, Value = 70, Unit = GeneralMeasurementUnit.BeatsPerMinute,
        };
        var journal = new JournalRecord { ProfileId = profile.Id, Date = date, MoodScore = 0.5 };
        var milestone = new Milestone { ProfileId = profile.Id, Name = "Sample milestone", Date = date.AddDays(30), Notes = "Sample notes" };
        var marker = new LabMarker { ProfileId = profile.Id, Code = "TEST", DisplayName = "Sample marker", DefaultUnit = LabUnit.PgPerMl };
        var item = new LabItem { MarkerId = marker.Id, Value = 40, Unit = LabUnit.PgPerMl, CalibrationReview = CalibrationReview.Reviewed };
        item.SourceLine = "Example original result";
        var report = new LabReport
        {
            ProfileId = profile.Id, CollectionDate = date, ReportDate = date, Items = [item],
            SourceKind = RecordSourceKind.DocumentExtraction, SourceText = "Example original report",
            Location = "Lab", AssayMethod = "Example method",
        };
        var plan = new MedicationPlan
        {
            ProfileId = profile.Id, Name = "Sample plan", StartsOn = date,
            Doses = [new PlanDose { UtcTime = new TimeOnly(8, 0), Dose = new() { MedicationId = product.Id, Quantity = 1, Unit = MedicationDoseUnit.Tablet } }],
        };
        var scheduledDose = Assert.Single(plan.OccurrencesOn(date));
        var plannedLog = new MedicationLog { ProfileId = profile.Id, Date = date, Status = MedicationStatus.Deferred };
        plannedLog.LinkSchedule(scheduledDose);
        var deferredUntil = scheduledDose.ScheduledAt.AddHours(1).AddTicks(1);
        plannedLog.DeferredUntil = deferredUntil.ToOffset(offsetTime.Offset);
        var lot = new InventoryLot { ProfileId = profile.Id, MedicationId = product.Id, BatchNumber = "Sample lot", Unit = MedicationDoseUnit.Tablet };
        lot.Record(new StockEntry(Guid.NewGuid(), offsetTime, StockAction.Receipt, 10));
        var medical = new MedicalEvent { ProfileId = profile.Id, Title = "Sample event", Date = date };
        var symptom = new SymptomDefinition { ProfileId = profile.Id, Name = "Sample symptom" };
        var symptomRecord = new SymptomRecord { ProfileId = profile.Id, SymptomDefinitionId = symptom.Id, JournalRecordId = journal.Id, StartedAt = offsetTime };
        var file = new Attachment { MedicalEventId = medical.Id, FileName = "sample.bin", Content = [1] };
        var model = new PersonalPkModel
        {
            TargetId = "Estradiol", AlgorithmId = "DualDepot", ParameterSetId = "HRTDB",
            ProfileId = profile.Id, ModelName = "Sample model", ModelVersion = "1", MarkerId = marker.Id,
            RouteAdjustments = [new PkRouteAdjustment { CompoundCode = "E2", MedicationId = product.Id, Source = "Sample" }],
            FittedAt = offsetTime, FitMethod = "Sample method",
            Parameters = [new PkParameter { Name = "rate", Values = [new() { Value = 1 }], Unit = "1/h" }],
            Observations = [new PkObservation { LabItemId = item.Id, CollectedAt = offsetTime, Observed = 40, Predicted = 35, Unit = "pg/mL" }],
        };

        db.EstimationPreferences.Add(new EstimationPreference
        {
            TargetId = model.TargetId, AlgorithmId = model.AlgorithmId, ParameterSetId = model.ParameterSetId,
            CalibrationMethodId = "None", ProfileId = profile.Id, PersonalPkModelId = model.Id,
        });
        db.AddRange(product, profile, body, general, journal, marker, report, plan, lot, medical, symptom, symptomRecord, file, model);
        db.Milestones.Add(milestone);
        db.MedicationLogs.Add(MedicationLogEntity.FromDomain(plannedLog));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var storedProduct = await db.Medications.SingleAsync();
        Assert.Equal(product.SubstanceCode, storedProduct.SubstanceCode);
        Assert.Equal(product.BrandName, storedProduct.BrandName);
        Assert.Equal(2m, Assert.Single(storedProduct.CompoundInfo!.Ingredients).Strength);
        Assert.Equal(profile.DisplayName, (await db.Profiles.SingleAsync()).DisplayName);
        var storedBody = await db.BodyMeasurementRecords.SingleAsync();
        Assert.Equal(body.Height, storedBody.Height);
        Assert.Equal((body.Bust, body.BustUnit), (storedBody.Bust, storedBody.BustUnit));
        Assert.Equal((body.Underbust, body.UnderbustUnit), (storedBody.Underbust, storedBody.UnderbustUnit));
        Assert.Equal((body.Waist, body.WaistUnit), (storedBody.Waist, storedBody.WaistUnit));
        Assert.Equal((body.Hips, body.HipsUnit), (storedBody.Hips, storedBody.HipsUnit));
        Assert.Equal(general.Unit, (await db.GeneralMeasurementRecords.SingleAsync()).Unit);
        Assert.Equal(journal.MoodScore, (await db.JournalRecords.SingleAsync()).MoodScore);
        var storedMilestone = await db.Milestones.SingleAsync();
        Assert.Equal((milestone.Id, milestone.ProfileId, milestone.Name, milestone.Date, milestone.Notes),
            (storedMilestone.Id, storedMilestone.ProfileId, storedMilestone.Name, storedMilestone.Date, storedMilestone.Notes));
        Assert.Equal(marker.Id, (await db.LabMarkers.SingleAsync(row => row.Code == marker.Code)).Id);
        Assert.True(await db.LabMarkers.AnyAsync(row => row.IsBuiltIn && row.Code == "E2"));
        var storedReport = await db.LabReports.Include(row => row.Items).SingleAsync();
        Assert.Equal(date, storedReport.CollectionDate);
        Assert.Equal(date, storedReport.ReportDate);
        Assert.Null(storedReport.CollectionTime);
        Assert.Null(storedReport.ReportTime);
        var storedItem = Assert.Single(storedReport.Items);
        Assert.Equal(report.SourceKind, storedReport.SourceKind);
        Assert.Equal(report.SourceText, storedReport.SourceText);
        Assert.Equal(report.Location, storedReport.Location);
        Assert.Equal(report.AssayMethod, storedReport.AssayMethod);
        Assert.Equal(item.SourceLine, storedItem.SourceLine);
        Assert.Equal(report.Id, storedItem.ReportId);
        Assert.Equal(marker.Id, storedItem.MarkerId);
        Assert.NotNull(storedItem.ReviewedAt);
        Assert.Equal(product.Id, Assert.Single((await db.MedicationPlans.SingleAsync()).OccurrencesOn(date)).Dose.MedicationId);
        var storedLog = (await db.MedicationLogs
            .Where(row => row.DeferredUntil > deferredUntil.AddTicks(-1))
            .OrderBy(row => row.DeferredUntil)
            .SingleAsync()).ToDomain();
        Assert.Equal(profile.Id, storedLog.ProfileId);
        Assert.Equal(profile.Id, scheduledDose.ProfileId);
        Assert.Equal(scheduledDose.PlanDoseId, storedLog.PlanDoseId);
        Assert.Equal(scheduledDose.ScheduledAt, storedLog.ScheduledAt);
        Assert.Equal(deferredUntil, storedLog.DeferredUntil);
        Assert.Equal(TimeSpan.Zero, storedLog.DeferredUntil!.Value.Offset);
        Assert.Null(storedLog.Time);
        Assert.Equal(scheduledDose.Dose.Quantity, storedLog.PlannedDose!.Quantity);
        var storedLot = await db.InventoryLots.SingleAsync();
        Assert.Equal(10m, storedLot.Remaining);
        Assert.True(Assert.Single(storedLot.Entries).RecordedAt.EqualsExact(now));
        Assert.Equal(medical.Title, (await db.MedicalEvents.SingleAsync()).Title);
        Assert.Equal(symptom.Name, (await db.SymptomDefinitions.SingleAsync()).Name);
        var storedSymptom = await db.SymptomRecords.SingleAsync();
        Assert.Equal(journal.Id, storedSymptom.JournalRecordId);
        Assert.True(storedSymptom.StartedAt.EqualsExact(now));
        Assert.Equal(file.Content, (await db.Attachments.SingleAsync()).Content);
        var storedModel = await db.PersonalPkModels.SingleAsync();
        Assert.Equal(model.Id, (await db.EstimationPreferences.SingleAsync()).PersonalPkModelId);
        Assert.Equal(product.Id, Assert.Single(storedModel.RouteAdjustments).MedicationId);
        Assert.Equal(model.Id, Assert.Single(storedModel.Parameters).ModelId);
        Assert.Equal(TimeSpan.Zero, storedModel.FittedAt!.Value.Offset);
        Assert.Equal(1, Assert.Single(storedModel.Parameters.Single().Values).Value);
        var storedObservation = Assert.Single(storedModel.Observations);
        Assert.Equal(item.Id, storedObservation.LabItemId);
        Assert.True(storedObservation.CollectedAt.EqualsExact(now));

        var error = await Assert.ThrowsAsync<SqliteException>(() => db.MedicationLogs
            .Where(log => log.Id == storedLog.Id).ExecuteUpdateAsync(set => set.SetProperty(log => log.MedicationId, (Guid?)null)));
        Assert.Contains("CK_MedicationSource", error.Message);
        storedModel.Parameters.Single().Values[0] = new() { Value = 2 };
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task SaveChangesAsync_ConvertedMedicationLog_PreservesHistoricalSnapshot()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var product = new Medication { ProfileId = profile.Id, GenericName = "Original product", SubstanceCode = "E2" };
        var log = new MedicationLog
        {
            ProfileId = profile.Id, MedicationId = product.Id, Date = new DateOnly(2026, 12, 24),
            Time = new TimeOnly(8, 0), SourceApp = "Test", ExternalId = "Sample log",
            Dose = 1m, DoseUnit = MedicationDoseUnit.Mg, Notes = "Original event",
        };
        log.CaptureDose(product);
        product.GenericName = "Renamed product";
        var row = MedicationLogEntity.FromDomain(log);

        Assert.Equal(JsonConvert.SerializeObject(log, HrtDbSerializationSettings.Default),
            JsonConvert.SerializeObject(row.ToDomain(), HrtDbSerializationSettings.Default));
        db.AddRange(profile, product, row);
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
        var profile = new Profile();
        var product = new Medication { ProfileId = profile.Id, GenericName = "Sample device" };
        var lot = new InventoryLot { ProfileId = profile.Id, MedicationId = product.Id, Unit = unit };
        var start = new MedicationLog
        {
            ProfileId = profile.Id, MedicationId = product.Id, Date = new DateOnly(2026, 12, 23),
            EventType = startType, Route = route, Dose = 1, DoseUnit = unit, InventoryLotId = lot.Id,
        };
        var removal = new MedicationLog
        {
            ProfileId = profile.Id, MedicationId = product.Id, Date = start.Date.AddDays(1),
            EventType = removalType, Route = route, StartEventId = start.Id,
        };
        db.AddRange(profile, product, lot, MedicationLogEntity.FromDomain(removal), MedicationLogEntity.FromDomain(start));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var stored = await db.MedicationLogs.Include(row => row.StartEvent).SingleAsync(row => row.Id == removal.Id);
        Assert.Equal(startType, stored.StartType);
        var storedStart = Assert.IsType<MedicationLogEntity>(stored.StartEvent);
        Assert.Equal(start.Id, storedStart.Id);
        Assert.Equal(lot.Id, storedStart.InventoryLotId);
        Assert.Null(stored.InventoryLotId);
        Assert.Equal(removalType, stored.ToDomain().EventType);
        Assert.Null(stored.Snapshot);

        var error = await Assert.ThrowsAsync<SqliteException>(() => db.MedicationLogs.Where(log => log.Id == removal.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(log => log.InventoryLotId, (Guid?)lot.Id)));
        Assert.Contains("CK_InventoryLotUsage", error.Message);

        db.ChangeTracker.Clear();
        var duplicate = new MedicationLog(removal) { Id = Guid.NewGuid() };
        db.MedicationLogs.Add(MedicationLogEntity.FromDomain(duplicate));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task SaveChangesAsync_LabReportTimeWithoutADate_IsRejected()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        db.AddRange(profile, new LabReport
        {
            ProfileId = profile.Id, CollectionDate = new DateOnly(2026, 12, 24), ReportTime = new TimeOnly(8, 0),
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("CK_ReportTime", Assert.IsType<SqliteException>(error.InnerException).Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("LOT-A01")]
    public async Task SaveChangesAsync_InventoryLot_RoundTripsWithOrWithoutBatchNumber(string? batchNumber)
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var product = new Medication { ProfileId = profile.Id, GenericName = "Sample" };
        var lot = new InventoryLot
        {
            ProfileId = profile.Id, MedicationId = product.Id, Unit = MedicationDoseUnit.Tablet, BatchNumber = batchNumber,
        };
        db.AddRange(profile, product, lot);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(batchNumber, (await db.InventoryLots.SingleAsync()).BatchNumber);
    }

    [Fact]
    public async Task Preferences_EnforceScopeAndProtectFittedSettings()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var model = new PersonalPkModel
        {
            ProfileId = profile.Id, TargetId = "External", AlgorithmId = "Custom", ParameterSetId = "A",
            ModelName = "Example", ModelVersion = "1", FittedAt = DateTimeOffset.UtcNow, FitMethod = "External",
            RouteAdjustments =
            [
                new() { CompoundCode = "Example", Source = "Test", Settings = [new() { Name = "Scale", DecimalValue = 2 }] },
            ],
        };
        EstimationPreference Preference() => new()
        {
            ProfileId = profile.Id, TargetId = model.TargetId, AlgorithmId = model.AlgorithmId,
            ParameterSetId = model.ParameterSetId, PersonalPkModelId = model.Id, CalibrationMethodId = "Other",
            Settings = [new() { Name = "Mode", TextValue = "Example" }, new() { Name = "Enabled", BooleanValue = false }],
        };
        var preference = Preference();
        db.AddRange(profile, model, preference);
        for (var i = 0; i < 2; i++)
        {
            var archived = Preference();
            archived.ArchivedAt = DateTimeOffset.UtcNow;
            db.Add(archived);
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        db.Add(Preference());
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        var row = await db.PkRouteAdjustments.SingleAsync();
        Assert.Equal(2m, Assert.Single(row.Settings).DecimalValue);
        row.Settings.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        var active = await db.EstimationPreferences.SingleAsync(p => p.ArchivedAt == null);
        Assert.False(active.Settings.Single(s => s.Name == "Enabled").BooleanValue);
        active.Settings.Add(new() { Name = "Invalid", BooleanValue = true, DecimalValue = 2 });
        await Assert.ThrowsAsync<ArgumentException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        db.Add(new PersonalPkModel
        {
            ProfileId = profile.Id, TargetId = "Other", AlgorithmId = "Custom", ParameterSetId = "A",
            SeriesId = model.SeriesId, Revision = 2, ModelName = "Example", ModelVersion = "2",
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        var fitted = await db.PersonalPkModels.SingleAsync();
        fitted.ArchivedAt = DateTimeOffset.UtcNow;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        (await db.EstimationPreferences.SingleAsync(p => p.ArchivedAt == null)).PersonalPkModelId = null;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        db.RemoveRange(await db.EstimationPreferences.ToListAsync());
        db.Remove(await db.PersonalPkModels.SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Remove(await db.Profiles.SingleAsync());
        await db.SaveChangesAsync();
        Assert.Empty(await db.PersonalPkModels.ToListAsync());
    }

    private static HrtDbContext CreateContext() => new(new DbContextOptionsBuilder<HrtDbContext>()
        .UseSqlite("Data Source=:memory:;Foreign Keys=True").Options);
}
