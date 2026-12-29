using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Entities;
using MedicationLogEntity = HRTDB.Entities.Entities.MedicationLog;

namespace HRTDB.Domain.Tests.Persistence;

public sealed class ProfileOwnershipTests
{
    private const int ForeignKeyConstraint = 787;
    private const int CheckConstraint = 275;
    private const int UniqueConstraint = 2067;
    private static readonly DateOnly _date = new(2026, 12, 24);
    private static readonly DateTimeOffset _instant = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SaveChangesAsync_TwoMinimalProfiles_CanShareBuiltInMarkersAndKeepPersonalDefinitionsSeparate()
    {
        await using var db = await CreateDatabaseAsync();
        var first = new Profile();
        var second = new Profile();
        var shared = BuiltInLabMarkers.Create().First();
        var firstMarker = CreateMarker(first.Id);
        var secondMarker = CreateMarker(second.Id);
        var firstMedication = CreateMedication(first);
        var secondMedication = CreateMedication(second);
        var firstReport = CreateReport(first, shared.Id, firstMarker.Id);
        var secondReport = CreateReport(second, shared.Id, secondMarker.Id);
        var firstLog = CreateLog(firstMedication);
        var secondLog = CreateLog(secondMedication);

        db.AddRange(first, second, firstMarker, secondMarker, firstMedication, secondMedication, firstReport, secondReport,
            new SymptomDefinition { ProfileId = first.Id, Name = "Fatigue" },
            new SymptomDefinition { ProfileId = second.Id, Name = "Fatigue" },
            MedicationLogEntity.FromDomain(firstLog), MedicationLogEntity.FromDomain(secondLog));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var stored = await db.Profiles.SingleAsync(profile => profile.Id == first.Id);
        Assert.Null(stored.DisplayName);
        Assert.Null(stored.DateOfBirth);
        Assert.Null(stored.Agab);
        Assert.Null(stored.HrtType);
        var report = await db.LabReports.Include(row => row.Items).SingleAsync(row => row.ProfileId == first.Id);
        Assert.Equal(firstReport.Id, report.Id);
        Assert.Contains(report.Items, item => item.MarkerId == shared.Id);
        Assert.Contains(report.Items, item => item.MarkerId == firstMarker.Id);
        Assert.Equal(firstLog.Id, await db.MedicationLogs.Where(row => row.ProfileId == first.Id).Select(row => row.Id).SingleAsync());
        Assert.Equal(secondLog.Id, await db.MedicationLogs.Where(row => row.ProfileId == second.Id).Select(row => row.Id).SingleAsync());
        await AssertRejectedAsync(db, CreateMarker(first.Id), UniqueConstraint);
        await AssertRejectedAsync(db, CreateReport(first, shared.Id), UniqueConstraint);
    }

    [Fact]
    public async Task SaveChangesAsync_RecordsWithoutAValidProfile_AreRejected()
    {
        await using var db = await CreateDatabaseAsync();
        db.JournalRecords.Add(new JournalRecord { Date = _date });
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        await AssertRejectedAsync(db, new JournalRecord { ProfileId = Guid.NewGuid(), Date = _date });
        await AssertRejectedAsync(db, CreateMarker(null), CheckConstraint);
    }

    [Fact]
    public async Task SaveChangesAsync_MedicationRelationshipsAcrossProfiles_AreRejected()
    {
        await using var db = await CreateDatabaseAsync();
        var first = new Profile();
        var second = new Profile();
        var firstMedication = CreateMedication(first);
        var secondMedication = CreateMedication(second);
        var plan = new MedicationPlan { ProfileId = second.Id, Name = "Sample plan", StartsOn = _date };
        var dose = new PlanDose { PlanId = plan.Id, Dose = new() { MedicationId = secondMedication.Id, Unit = MedicationDoseUnit.Mg, Quantity = 1 } };
        var patch = new MedicationLog
        {
            ProfileId = second.Id, MedicationId = secondMedication.Id, Date = _date, EventType = MedicationEventType.PatchApplied,
            Route = RouteOfAdministration.TransdermalPatch, Dose = 1, DoseUnit = MedicationDoseUnit.Patch,
        };
        db.AddRange(first, second, firstMedication, secondMedication, plan, MedicationLogEntity.FromDomain(patch));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        db.PlanDoses.Add(dose);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await AssertRejectedAsync(db, new PlanDose
        {
            PlanId = plan.Id, Dose = new() { MedicationId = firstMedication.Id, Unit = MedicationDoseUnit.Mg, Quantity = 1 },
        });
        await AssertRejectedAsync(db, new InventoryLot
        {
            ProfileId = first.Id, MedicationId = secondMedication.Id, BatchNumber = "Sample batch", Unit = MedicationDoseUnit.Mg,
        });
        await AssertRejectedAsync(db, MedicationLogEntity.FromDomain(new MedicationLog
        {
            ProfileId = first.Id, MedicationId = firstMedication.Id, Date = _date, Status = MedicationStatus.Skipped,
            PlanDoseId = dose.Id, ScheduledAt = _instant, PlannedDose = new() { MedicationId = firstMedication.Id, Quantity = 1, Unit = MedicationDoseUnit.Mg },
        }));
        await AssertRejectedAsync(db, MedicationLogEntity.FromDomain(new MedicationLog
        {
            ProfileId = first.Id, MedicationId = firstMedication.Id, Date = _date, EventType = MedicationEventType.PatchRemoved,
            Route = RouteOfAdministration.TransdermalPatch, StartEventId = patch.Id,
        }));
    }

    [Fact]
    public void MedicationNavigations_CannotReplaceAnExplicitOwner()
    {
        var first = CreateMedication(new Profile());
        var second = CreateMedication(new Profile());
        var log = MedicationLogEntity.FromDomain(CreateLog(first));
        var otherLog = MedicationLogEntity.FromDomain(CreateLog(second));

        Assert.Throws<InvalidOperationException>(() => { log.Medication = second; });
        Assert.Throws<InvalidOperationException>(() => { log.StartEvent = otherLog; });
        Assert.Throws<InvalidOperationException>(() => { log.RemovalEvent = otherLog; });
        Assert.Equal(first.ProfileId, log.ProfileId);
    }

    [Fact]
    public async Task SaveChangesAsync_FitAndMarkerRelationshipsAcrossProfiles_AreRejected()
    {
        await using var db = await CreateDatabaseAsync();
        var first = new Profile();
        var second = new Profile();
        var shared = BuiltInLabMarkers.Create().First();
        var secondMarker = CreateMarker(second.Id);
        var firstMedication = CreateMedication(first);
        var firstReport = CreateReport(first);
        var secondReport = CreateReport(second, shared.Id);
        var model = new PersonalPkModel
        {
            TargetId = "Estradiol", AlgorithmId = "DualDepot", ParameterSetId = "HRTDB",
            ProfileId = first.Id, MarkerId = shared.Id, ModelName = "Model", ModelVersion = "1",
        };
        db.AddRange(first, second, secondMarker, firstMedication, firstReport, secondReport, model);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var firstItem = new LabItem { ReportId = firstReport.Id, MarkerId = shared.Id, Value = 20, Unit = LabUnit.PgPerMl };
        db.LabItems.Add(firstItem);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var draft = await db.PersonalPkModels.SingleAsync();
        draft.FittedAt = DateTimeOffset.UtcNow;
        draft.FitMethod = "Sample";
        db.PkObservations.Add(CreateObservation(model.Id, firstItem.Id));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var other = new PersonalPkModel
        {
            TargetId = "Estradiol", AlgorithmId = "DualDepot", ParameterSetId = "HRTDB",
            ProfileId = first.Id, MarkerId = shared.Id, ModelName = "Other", ModelVersion = "1",
            FittedAt = DateTimeOffset.UtcNow, FitMethod = "Sample",
        };
        other.Observations.Add(CreateObservation(other.Id, Assert.Single(secondReport.Items).Id));
        await AssertRejectedAsync(db, other);
        await AssertRejectedAsync(db, new LabItem
        {
            ReportId = firstReport.Id, MarkerId = secondMarker.Id, Value = 20, Unit = LabUnit.PgPerMl,
        }, CheckConstraint);
        await AssertRejectedAsync(db, new PersonalPkModel
        {
            TargetId = "Estradiol", AlgorithmId = "DualDepot", ParameterSetId = "HRTDB",
            ProfileId = first.Id, MarkerId = secondMarker.Id, ModelName = "Model", ModelVersion = "2",
        }, CheckConstraint);

        var storedItem = await db.LabItems.SingleAsync(item => item.Id == firstItem.Id);
        storedItem.MarkerId = secondMarker.Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        Assert.Equal(shared.Id, await db.LabItems.Where(item => item.Id == firstItem.Id).Select(item => item.MarkerId).SingleAsync());
    }

    [Fact]
    public async Task SaveChangesAsync_SymptomsRequireMatchingProfiles_AndJournalDeletionKeepsOwnership()
    {
        await using var db = await CreateDatabaseAsync();
        var first = new Profile();
        var second = new Profile();
        var definition = new SymptomDefinition { ProfileId = first.Id, Name = "Fatigue" };
        var journal = new JournalRecord { ProfileId = first.Id, Date = _date };
        var otherJournal = new JournalRecord { ProfileId = second.Id, Date = _date };
        var symptom = new SymptomRecord
        {
            ProfileId = first.Id, SymptomDefinitionId = definition.Id, JournalRecordId = journal.Id, StartedAt = _instant,
        };
        db.AddRange(first, second, definition, journal, otherJournal, symptom);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await AssertRejectedAsync(db, new SymptomRecord
        {
            ProfileId = first.Id, SymptomDefinitionId = definition.Id, JournalRecordId = otherJournal.Id, StartedAt = _instant,
        });
        await AssertRejectedAsync(db, new SymptomRecord
        {
            ProfileId = second.Id, SymptomDefinitionId = definition.Id, StartedAt = _instant,
        });
        await db.JournalRecords.Where(row => row.Id == journal.Id).ExecuteDeleteAsync();
        var stored = await db.SymptomRecords.SingleAsync();
        Assert.Equal(first.Id, stored.ProfileId);
        Assert.Null(stored.JournalRecordId);
    }

    private static Medication CreateMedication(Profile profile) => new() { ProfileId = profile.Id, GenericName = "Sample" };

    private static MedicationLog CreateLog(Medication medication) => new()
    {
        ProfileId = medication.ProfileId, MedicationId = medication.Id, Date = _date, Dose = 1, DoseUnit = MedicationDoseUnit.Mg,
        SourceApp = "Test", ExternalId = "Source log",
    };

    private static LabMarker CreateMarker(Guid? profileId) => new()
    {
        ProfileId = profileId, Code = "CUSTOM", DisplayName = "Sample marker", DefaultUnit = LabUnit.PgPerMl,
    };

    private static LabReport CreateReport(Profile profile, params Guid[] markerIds) => new()
    {
        ProfileId = profile.Id, CollectionDate = _date, SourceApp = "Test", ExternalId = "Source report",
        Items = markerIds.Select(id => new LabItem { MarkerId = id, Value = 20, Unit = LabUnit.PgPerMl }).ToList(),
    };

    private static PkObservation CreateObservation(Guid modelId, Guid itemId) => new()
    {
        ModelId = modelId, LabItemId = itemId, CollectedAt = _instant, Observed = 20, Predicted = 18, Unit = "pg/mL",
    };

    private static async Task AssertRejectedAsync(HrtDbContext db, TrackedRecord record, int constraint = ForeignKeyConstraint)
    {
        db.Add(record);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(constraint, Assert.IsType<SqliteException>(error.InnerException).SqliteExtendedErrorCode);
        db.ChangeTracker.Clear();
    }

    private static async Task<HrtDbContext> CreateDatabaseAsync()
    {
        var db = new HrtDbContext(new DbContextOptionsBuilder<HrtDbContext>()
            .UseSqlite("Data Source=:memory:;Foreign Keys=True").Options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        return db;
    }
}
