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
        sublingual.SublingualDurationMinutes = 4;
        var topical = ForProduct(gel, RouteOfAdministration.TransdermalGel, MedicationDoseUnit.Pumps);
        topical.AdministrationSite = "Sample site";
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
        Assert.Equal(4m, stored[RouteOfAdministration.Sublingual].SublingualDurationMinutes);
        Assert.Equal("Sample site", stored[RouteOfAdministration.TransdermalGel].AdministrationSite);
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
            ProfileId = profile.Id, Date = _date, Route = RouteOfAdministration.TransdermalGel, AdministrationSite = "Sample site",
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
    public async Task SaveChangesAsync_CompletedRouteSpecificEntry_RequiresItsOwnDetails(
        RouteOfAdministration route, string? site, int? durationMinutes)
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var profile = new Profile();
        var log = new MedicationLogEntity
        {
            ProfileId = profile.Id, Date = _date, Route = route, AdministrationSite = site, SublingualDurationMinutes = durationMinutes,
        };
        log.CaptureDirectDose([new("Estradiol", "E2", 1m)]);
        db.AddRange(profile, log);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("CK_AdministrationDetails", Assert.IsType<SqliteException>(error.InnerException).Message);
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

    private static MedicationLogEntity ForProduct(Medication product, RouteOfAdministration route, MedicationDoseUnit unit) => new()
    {
        ProfileId = product.ProfileId, MedicationId = product.Id, Date = _date, Route = route, Dose = 1m, DoseUnit = unit,
    };

    private static HrtDbContext CreateContext() => new(new DbContextOptionsBuilder<HrtDbContext>()
        .UseSqlite("Data Source=:memory:;Foreign Keys=True").Options);
}
