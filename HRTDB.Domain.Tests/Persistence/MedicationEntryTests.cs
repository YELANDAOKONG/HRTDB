using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using HRTDB.Catalog;
using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Entities;
using MedicationLogEntity = HRTDB.Entities.Entities.MedicationLog;

namespace HRTDB.Domain.Tests.Persistence;

public sealed class MedicationEntryTests
{
    private const int ForeignKeyConstraint = 787;
    private static readonly DateOnly _date = new(2026, 12, 24);

    [Fact]
    public async Task SaveChangesAsync_CatalogEntries_UseOriginalProductSpecificationsAndRouteDetails()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var tablet = BuiltInMedicationCatalog.Find("progynova-1-mg")!.CreateMedication(profile.Id);
        var gel = BuiltInMedicationCatalog.Find("oestrogel-pump-0-06-percent")!.CreateMedication(profile.Id);
        tablet.ProductCode = "LABEL-001";
        var oral = ForProduct(tablet, RouteOfAdministration.Oral, MedicationDoseUnit.Tablet);
        var sublingual = ForProduct(tablet, RouteOfAdministration.Sublingual, MedicationDoseUnit.Tablet);
        sublingual.Administration = new() { Sublingual = new(4) };
        var topical = ForProduct(gel, RouteOfAdministration.TransdermalGel, MedicationDoseUnit.Pumps);
        topical.Administration = new() { Site = new(new BodyRegion("Sample")) };
        db.AddRange(profile, tablet, gel, oral, sublingual, topical);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var storedTablet = await db.Medications.SingleAsync(item => item.Id == tablet.Id);
        Assert.Equal("LABEL-001", storedTablet.ProductCode);
        storedTablet.ProductCode = "LABEL-002";
        storedTablet.CompoundInfo = new CompoundInfo { Ingredients = [new("Changed", "EV", 10, MedicationDoseUnit.Tablet)] };
        var detached = (await db.MedicationLogs.AsNoTracking().SingleAsync(log => log.Id == oral.Id)).ToDomain();
        detached.Notes = "Updated notes";
        db.Update(MedicationLogEntity.FromDomain(detached));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var stored = await db.MedicationLogs.Include(log => log.Medication).ToDictionaryAsync(log => log.Route);
        var oralLog = stored[RouteOfAdministration.Oral];
        Assert.Equal(tablet.Id, oralLog.Medication!.Id);
        Assert.Equal("Updated notes", oralLog.Notes);
        Assert.Equal("LABEL-001", oralLog.Snapshot!.ProductCode);
        Assert.Equal(1m, Assert.Single(oralLog.Snapshot.Ingredients).CompoundMassMg);
        Assert.Equal(4m, stored[RouteOfAdministration.Sublingual].Administration.Sublingual!.DurationMinutes);
        Assert.Equal("Sample", stored[RouteOfAdministration.TransdermalGel].Administration.Site!.Region.Value);
        Assert.Equal(0.75m, Assert.Single(stored[RouteOfAdministration.TransdermalGel].Snapshot!.Ingredients).CompoundMassMg);
    }

    [Fact]
    public async Task SaveChangesAsync_DirectEntries_RoundTripWithoutAnyMedicationRows()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var oral = new MedicationLog { ProfileId = profile.Id, Date = _date, Route = RouteOfAdministration.Oral };
        oral.CaptureDirectDose([new("Estradiol valerate", "EV", 2m), new("Cyproterone acetate", "CPA", 1m)]);
        var gel = new MedicationLog
        {
            ProfileId = profile.Id, Date = _date, Route = RouteOfAdministration.TransdermalGel, Administration = new() { Site = new(new BodyRegion("Sample")) },
        };
        gel.CaptureDirectDose(new CompoundInfo
        {
            ContainerWeightGrams = 80,
            Ingredients = [new("Estradiol", "E2", 0.06m, MedicationDoseUnit.Gram, IsPercent: true)],
        }, 1.25m, MedicationDoseUnit.Gram);
        var injection = new MedicationLog { ProfileId = profile.Id, Date = _date, Route = RouteOfAdministration.IntramuscularInjection };
        injection.CaptureDirectDose([new("Estradiol valerate", "EV", 1.5m)]);
        db.AddRange(profile, MedicationLogEntity.FromDomain(oral), MedicationLogEntity.FromDomain(gel), MedicationLogEntity.FromDomain(injection));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var rows = await db.MedicationLogs.Include(log => log.Medication).ToDictionaryAsync(log => log.Route);
        Assert.Empty(await db.Medications.ToListAsync());
        Assert.All(rows.Values, log =>
        {
            Assert.Equal(profile.Id, log.ProfileId);
            Assert.Null(log.MedicationId);
            Assert.Null(log.Medication);
            Assert.Null(log.Snapshot!.MedicationId);
        });
        var oralLog = rows[RouteOfAdministration.Oral];
        Assert.Null(oralLog.Dose);
        Assert.Null(oralLog.DoseUnit);
        Assert.False(oralLog.IsDoseUnknown);
        Assert.Equal([2m, 1m], oralLog.Snapshot!.Ingredients.Select(item => item.CompoundMassMg));
        var gelLog = rows[RouteOfAdministration.TransdermalGel];
        Assert.Equal(1.25m, gelLog.Dose);
        Assert.Equal(0.75m, Assert.Single(gelLog.Snapshot!.Ingredients).CompoundMassMg);
        Assert.Equal(1.5m, Assert.Single(rows[RouteOfAdministration.IntramuscularInjection].Snapshot!.Ingredients).CompoundMassMg);

        gelLog.Dose = 2m;
        oralLog.Notes = "Updated notes";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(1.2m, Assert.Single((await db.MedicationLogs.FindAsync(gel.Id))!.Snapshot!.Ingredients).CompoundMassMg);
        Assert.Equal([2m, 1m], (await db.MedicationLogs.FindAsync(oral.Id))!.Snapshot!.Ingredients.Select(item => item.CompoundMassMg));

        var error = await Assert.ThrowsAsync<SqliteException>(() => db.MedicationLogs.Where(log => log.Id == oral.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(log => log.InventoryLotId, (Guid?)Guid.NewGuid())));
        Assert.Contains("CK_InventoryLotUsage", error.Message);
    }

    [Fact]
    public async Task SaveChangesAsync_InventoryLotLink_RoundTripsWithoutChangingStock()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var product = new Medication { ProfileId = profile.Id, GenericName = "Sample product" };
        var lot = new InventoryLot { ProfileId = profile.Id, MedicationId = product.Id, Unit = MedicationDoseUnit.Tablet };
        var receipt = new StockEntry(Guid.NewGuid(), new DateTimeOffset(_date, new TimeOnly(8, 0), TimeSpan.Zero), StockAction.Receipt, 5m);
        lot.Record(receipt);
        var log = new MedicationLog
        {
            ProfileId = profile.Id, MedicationId = product.Id, InventoryLotId = lot.Id,
            Date = _date, Route = RouteOfAdministration.Oral, Dose = 1m, DoseUnit = MedicationDoseUnit.Tablet,
        };
        db.AddRange(profile, product, lot, MedicationLogEntity.FromDomain(log));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var storedLog = await db.MedicationLogs.SingleAsync();
        var storedLot = await db.InventoryLots.SingleAsync();
        Assert.Equal(lot.Id, storedLog.ToDomain().InventoryLotId);
        Assert.Null(storedLot.BatchNumber);
        Assert.Equal(receipt, Assert.Single(storedLot.Entries));
        Assert.Equal(receipt.Quantity, storedLot.Remaining);

        var error = await Assert.ThrowsAsync<SqliteException>(() => db.InventoryLots.ExecuteDeleteAsync());
        Assert.Contains("FOREIGN KEY constraint failed", error.Message);

        storedLog.InventoryLotId = null;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Null((await db.MedicationLogs.SingleAsync()).InventoryLotId);
        Assert.Equal(receipt, Assert.Single((await db.InventoryLots.SingleAsync()).Entries));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChangesAsync_InventoryLotForDifferentMedication_RejectsSameAndDifferentOwners(bool sameOwner)
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var lotOwner = sameOwner ? profile : new Profile();
        var product = new Medication { ProfileId = profile.Id, GenericName = "Sample product" };
        var otherProduct = new Medication { ProfileId = lotOwner.Id, GenericName = "Other product" };
        var lot = new InventoryLot { ProfileId = lotOwner.Id, MedicationId = otherProduct.Id, Unit = MedicationDoseUnit.Tablet };
        db.AddRange(profile, lotOwner, product, otherProduct, lot);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var log = ForProduct(product, RouteOfAdministration.Oral, MedicationDoseUnit.Tablet);
        log.InventoryLotId = lot.Id;
        db.Add(log);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(ForeignKeyConstraint, Assert.IsType<SqliteException>(error.InnerException).SqliteExtendedErrorCode);
    }

    [Fact]
    public async Task SaveChangesAsync_MissedDoseCannotReferenceAnInventoryLot()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var product = new Medication { ProfileId = profile.Id, GenericName = "Sample product" };
        var lot = new InventoryLot { ProfileId = profile.Id, MedicationId = product.Id, Unit = MedicationDoseUnit.Tablet };
        db.AddRange(profile, product, lot, new MedicationLogEntity
        {
            ProfileId = profile.Id, MedicationId = product.Id, InventoryLotId = lot.Id,
            Date = _date, Route = RouteOfAdministration.Oral, Status = MedicationStatus.Missed,
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("CK_InventoryLotUsage", Assert.IsType<SqliteException>(error.InnerException).Message);
    }

    [Theory]
    [InlineData(RouteOfAdministration.TransdermalGel, null, null)]
    [InlineData(RouteOfAdministration.TransdermalGel, " \t", null)]
    [InlineData(RouteOfAdministration.Sublingual, null, null)]
    [InlineData(RouteOfAdministration.Sublingual, null, 0)]
    public async Task SaveChangesAsync_CompletedRouteSpecificEntry_DistinguishesMissingAndInvalidDetails(
        RouteOfAdministration route, string? site, int? durationMinutes)
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var log = new MedicationLogEntity
        {
            ProfileId = profile.Id, Date = _date, Route = route,
            Administration = new()
            {
                Site = site == null ? null : new(BodyRegion.Arm, Description: site),
                Sublingual = durationMinutes.HasValue ? new(durationMinutes.Value) : null,
            },
        };
        log.CaptureDirectDose([new("Estradiol", "E2", 1m)]);
        db.AddRange(profile, log);

        if (site is null && durationMinutes is null)
        {
            await db.SaveChangesAsync();
        }
        else
        {
            await Assert.ThrowsAsync<ArgumentException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task SaveChangesAsync_PatchWithMedicationNavigation_PersistsProductLink()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var product = new Medication { ProfileId = profile.Id, GenericName = "Sample patch" };
        var patch = new MedicationLogEntity
        {
            ProfileId = profile.Id, Medication = product, Date = _date, Route = RouteOfAdministration.TransdermalPatch,
            EventType = MedicationEventType.PatchApplied, Dose = 1, DoseUnit = MedicationDoseUnit.Patch,
        };

        db.AddRange(profile, patch);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var stored = await db.MedicationLogs.Include(log => log.Medication).SingleAsync();
        Assert.Equal(product.Id, stored.MedicationId);
        Assert.Equal(product.Id, Assert.IsType<Medication>(stored.Medication).Id);
    }

    [Fact]
    public async Task SaveChangesAsync_PatchRemovalWithDifferentProduct_FailsDespiteMatchingOwner()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var first = new Medication { ProfileId = profile.Id, GenericName = "First" };
        var second = new Medication { ProfileId = profile.Id, GenericName = "Second" };
        var start = ForProduct(first, RouteOfAdministration.TransdermalPatch, MedicationDoseUnit.Patch);
        start.EventType = MedicationEventType.PatchApplied;
        db.AddRange(profile, first, second, start);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        db.Add(new MedicationLogEntity
        {
            ProfileId = profile.Id, MedicationId = second.Id, Route = RouteOfAdministration.TransdermalPatch,
            Date = _date.AddDays(1), EventType = MedicationEventType.PatchRemoved, StartEventId = start.Id,
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(ForeignKeyConstraint, Assert.IsType<SqliteException>(error.InnerException).SqliteExtendedErrorCode);
    }

    [Theory]
    [InlineData(RouteOfAdministration.TransdermalPatch, MedicationDoseUnit.Patch, MedicationEventType.PatchRemoved)]
    [InlineData(RouteOfAdministration.Implant, MedicationDoseUnit.Implant, MedicationEventType.ImplantRemoved)]
    public async Task DirectDevice_PairsOnePhysicalDeviceWithoutInventingItsMass(
        RouteOfAdministration route, MedicationDoseUnit unit, MedicationEventType removed)
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var start = new MedicationLogEntity { ProfileId = profile.Id, Date = _date };
        start.RecordAdministration(new()
        {
            Route = route, Quantity = 1, Unit = unit, Device = new("Sample", "E2"),
            Administration = new() { Patch = unit == MedicationDoseUnit.Patch ? new(50) : null },
        });
        var end = new MedicationLogEntity
        {
            ProfileId = profile.Id, Date = _date.AddDays(1), EventType = removed, Route = route, StartEventId = start.Id,
        };
        db.AddRange(profile, start, end);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var pair = await db.MedicationLogs.OrderBy(l => l.Date).ToArrayAsync();
        Assert.Null(Assert.Single(pair[0].Snapshot!.Ingredients).CompoundMassMg);
        Assert.Equal(pair[0].Id, pair[1].StartEventId);
        Assert.Null(pair[1].Snapshot);
        Assert.Empty(db.Medications);
    }

    [Fact]
    public async Task DirectPlan_PreservesScheduledAmountsAndIndependentOutcomes()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var template = new MedicationTemplate
        {
            ProfileId = profile.Id, Name = "Two ingredients",
            Dose = new() { DirectIngredients = [new("A", "A", 1), new("B", "B", 2)] },
        };
        var dose = template.CreatePlanDose();
        dose.Recurrence = RecurrenceKind.FixedInterval;
        dose.AnchorAt = new DateTimeOffset(_date, TimeOnly.MinValue, TimeSpan.Zero);
        dose.Interval = TimeSpan.FromHours(8);
        var plan = new MedicationPlan { ProfileId = profile.Id, Name = "Plan", StartsOn = _date, Doses = [dose] };
        var times = plan.OccurrencesOn(_date).ToArray();
        var skipped = new MedicationLogEntity { ProfileId = profile.Id, Date = _date, Status = MedicationStatus.Skipped };
        skipped.LinkSchedule(times[0]);
        var completed = new MedicationLogEntity { ProfileId = profile.Id, Date = _date };
        completed.LinkSchedule(times[1]);
        completed.CaptureDirectDose([new("A", "A", 3)]);
        db.AddRange(profile, template, plan, skipped, completed);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var stored = await db.PlanDoses.SingleAsync();
        Assert.Equal(TimeSpan.FromHours(8), stored.Interval);
        stored.Dose = new() { DirectIngredients = [new("C", "C", 1)] };
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(2, (await db.MedicationTemplates.SingleAsync()).Dose.DirectIngredients.Count);
        Assert.Single((await db.PlanDoses.SingleAsync()).Dose.DirectIngredients);
        var logs = await db.MedicationLogs.OrderBy(l => l.ScheduledAt).ToArrayAsync();
        Assert.Null(logs[0].Snapshot);
        Assert.All(logs, l => Assert.Equal(2, l.PlannedDose!.DirectIngredients.Count));
        Assert.Equal(3, Assert.Single(logs[1].Snapshot!.Ingredients).CompoundMassMg);
    }

    [Fact]
    public async Task FormulationTemplate_RoundTripsOpenIdentifiersAndRejectsUnrelatedDetails()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var template = new MedicationTemplate
        {
            ProfileId = profile.Id, Name = "Example",
            Dose = new()
            {
                Formulation = new()
                {
                    Form = PreparationForm.Gel, Vehicle = new("client.base"), VehicleOrBase = "Example",
                    Ingredients = [new("Sample", "S", 1, MedicationDoseUnit.Gram)],
                },
                Quantity = 2, Unit = MedicationDoseUnit.Gram, Route = RouteOfAdministration.TransdermalGel,
                Administration = new() { Site = new(new("client.region"), Laterality.Left), Gel = new(100, 2, new("client.product")) },
            },
        };
        var log = new MedicationLogEntity { ProfileId = profile.Id, Date = _date, BodyWeightKg = 72 };
        log.RecordAdministration(template.Dose);
        log.EstimationInputs.Add(new("external", "scale", 1));
        db.AddRange(profile, template, log);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var read = await db.MedicationTemplates.SingleAsync();
        Assert.Equal(template.Dose.Administration, read.Dose.Administration);
        Assert.Equal("client.base", read.Dose.Formulation!.Vehicle!.Value);
        Assert.Single(read.Dose.Formulation.Ingredients);
        var stored = await db.MedicationLogs.SingleAsync();
        Assert.Equal(72, stored.BodyWeightKg);
        Assert.Equal("external", Assert.Single(stored.EstimationInputs).AlgorithmId);
        Assert.Equal(2, Assert.Single(stored.Snapshot!.Ingredients).CompoundMassMg);
        read.Dose = read.Dose with { Quantity = 3 };
        stored.Administration = stored.Administration with { Gel = new(200) };
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var edited = await db.MedicationTemplates.SingleAsync();
        Assert.Single(edited.Dose.Formulation!.Ingredients);
        Assert.Equal("client.region", edited.Dose.Administration.Site!.Region.Value);
        stored = await db.MedicationLogs.SingleAsync();
        Assert.Equal("client.region", stored.Administration.Site!.Region.Value);
        stored.Administration = new() { Patch = new(42) };
        await Assert.ThrowsAsync<ArgumentException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task RelationalSnapshots_PreserveIngredientOrderAndConversionsAfterProductChanges()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var product = new Medication
        {
            ProfileId = profile.Id, GenericName = "Sample",
            CompoundInfo = new()
            {
                Form = PreparationForm.Solution, Vehicle = VehicleType.Oil,
                Ingredients =
                [
                    new("First", "EV", 3.565m, MedicationDoseUnit.Ml),
                    new("Second", "E2", 1, MedicationDoseUnit.Ml),
                ],
            },
        };
        var first = ForProduct(product, RouteOfAdministration.IntramuscularInjection, MedicationDoseUnit.Ml);
        var second = ForProduct(product, RouteOfAdministration.IntramuscularInjection, MedicationDoseUnit.Ml);
        db.AddRange(profile, product, first, second);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var savedProduct = await db.Medications.SingleAsync(m => m.CompoundInfo!.Vehicle == VehicleType.Oil &&
            m.CompoundInfo.Ingredients.Any(i => i.SubstanceCode == "EV"));
        savedProduct.CompoundInfo = savedProduct.CompoundInfo! with { Notes = "Edited" };
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        savedProduct = await db.Medications.SingleAsync();
        Assert.Equal(2, savedProduct.CompoundInfo!.Ingredients.Count);
        savedProduct.CompoundInfo = new()
        {
            Vehicle = VehicleType.Aqueous, Ingredients = [new("Replacement", "T", 50, MedicationDoseUnit.Ml)],
        };
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var log = await db.MedicationLogs.SingleAsync(l => l.Id == first.Id &&
            l.Snapshot!.Ingredients.Any(i => i.Conversion!.ParentCode == "E2"));
        Assert.Equal(VehicleType.Oil, log.Snapshot!.Formulation!.Vehicle);
        log.Dose = 2;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var corrected = (await db.MedicationLogs.SingleAsync(l => l.Id == first.Id)).Snapshot!;
        Assert.Equal(VehicleType.Oil, corrected.Formulation!.Vehicle);
        Assert.Equal(["EV", "E2"], corrected.Ingredients.Select(i => i.Code));
        Assert.Equal([5.4476m, 2m], corrected.Ingredients.Select(i => i.ActiveEquivalentMg!.Value));
        Assert.Equal(1, (await db.MedicationLogs.SingleAsync(l => l.Id == second.Id)).Snapshot!.Quantity);
        Assert.Equal(VehicleType.Aqueous, (await db.Medications.SingleAsync()).CompoundInfo!.Vehicle);
    }

    [Fact]
    public async Task Template_RejectsProductFromAnotherProfile()
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var owner = new Profile();
        var other = new Profile();
        var medication = new Medication { ProfileId = owner.Id, GenericName = "Example" };
        var template = new MedicationTemplate
        {
            Name = "Example", ProfileId = other.Id,
            Dose = new() { MedicationId = medication.Id, Unit = MedicationDoseUnit.Tablet, Quantity = 1 },
        };
        db.AddRange(owner, other, medication, template);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(ForeignKeyConstraint, Assert.IsType<SqliteException>(error.InnerException).SqliteExtendedErrorCode);
    }

    private static MedicationLogEntity ForProduct(Medication product, RouteOfAdministration route, MedicationDoseUnit unit) => new()
    {
        ProfileId = product.ProfileId, MedicationId = product.Id, Date = _date, Route = route, Dose = 1m, DoseUnit = unit,
    };

    private static HrtDbContext CreateContext() => new(new DbContextOptionsBuilder<HrtDbContext>()
        .UseSqlite("Data Source=:memory:;Foreign Keys=True").Options);
}
