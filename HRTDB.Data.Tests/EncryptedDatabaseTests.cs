using System.Security.Cryptography;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Entities.Encryption;
using LogRow = HRTDB.Entities.Encryption.Entities.MedicationLog;
using LotRow = HRTDB.Entities.Encryption.Entities.InventoryLot;

namespace HRTDB.Data.Tests;

public sealed class EncryptedDatabaseTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory().FullName;
    private readonly byte[] _password = RandomNumberGenerator.GetBytes(24);
    private string FilePath => Path.Combine(_directory, "health.db");

    public void Dispose() => Directory.Delete(_directory, true);

    [Fact]
    public async Task RejectsPlaintextDatabaseWithoutModifyingItAsync()
    {
        var options = new SqliteConnectionStringBuilder { DataSource = FilePath, Pooling = false };
        await using (var connection = new SqliteConnection(options.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE Profiles (Id TEXT PRIMARY KEY)";
            await command.ExecuteNonQueryAsync();
        }
        var before = await File.ReadAllBytesAsync(FilePath);
        await Assert.ThrowsAsync<InvalidDataException>(() => EncryptedDatabase.OpenAsync(FilePath, _password));
        Assert.Equal(before, await File.ReadAllBytesAsync(FilePath));
    }

    [Fact]
    public async Task RejectsStaleWritesAndKeepsTheNewerValueAsync()
    {
        using var store = await EncryptedDatabase.OpenAsync(FilePath, _password);
        await using var first = store.CreateContext();
        await using var second = store.CreateContext();
        var profile = new Profile();
        first.Profiles.Add(profile);
        await first.SaveChangesAsync();
        var stale = await second.Profiles.SingleAsync();
        profile.Notes = "Newer";
        await first.SaveChangesAsync();
        stale.Notes = "Outdated";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        Assert.Equal(profile.Notes, (await second.Profiles.AsNoTracking().SingleAsync()).Notes);
    }

    [Fact]
    public async Task ReopensAndAuthenticatesFieldsAsync()
    {
        var birthday = new DateOnly(2000, 1, 2);
        var profile = new Profile { DisplayName = "Example", DateOfBirth = birthday, Notes = "" };
        using (var store = await EncryptedDatabase.OpenAsync(FilePath, _password))
        {
            await using var db = store.CreateContext();
            db.Profiles.Add(profile);
            db.Profiles.Add(new Profile { DisplayName = profile.DisplayName });
            await db.SaveChangesAsync();
            Assert.Equal(2, await db.Database.SqlQueryRaw<int>(
                "SELECT count(DISTINCT DisplayName) AS Value FROM Profiles WHERE typeof(DisplayName)='blob'").SingleAsync());
        }
        await Assert.ThrowsAsync<CryptographicException>(() =>
            EncryptedDatabase.OpenAsync(FilePath, RandomNumberGenerator.GetBytes(24)));
        using var reopened = await EncryptedDatabase.OpenAsync(FilePath, _password);
        await using var context = reopened.CreateContext();
        var loaded = await context.Profiles.AsNoTracking().SingleAsync(p => p.Id == profile.Id);
        Assert.Equal(profile.DisplayName, loaded.DisplayName);
        Assert.Equal(birthday, loaded.DateOfBirth);
        Assert.Equal("", loaded.Notes);
        Assert.Null(loaded.HrtStartDate);
        await context.Database.ExecuteSqlRawAsync("UPDATE Profiles SET DisplayName = zeroblob(length(DisplayName))");
        await Assert.ThrowsAsync<CryptographicException>(() => context.Profiles.ToListAsync());
    }

    [Fact]
    public async Task RejectsDuplicateNamesAndKeepsStoresIndependentAsync()
    {
        using var first = await EncryptedDatabase.OpenAsync(FilePath, _password);
        using var second = await EncryptedDatabase.OpenAsync(Path.Combine(_directory, "second.db"), _password);
        await using var db = first.CreateContext();
        await using var other = second.CreateContext();
        Assert.NotSame(db.Model, other.Model);
        Assert.Equal("E2", (await other.LabMarkers.ToListAsync()).Single(m => m.Id == BuiltInLabMarkers.Create()[0].Id).Code);
        var owner = new Profile();
        db.Profiles.Add(owner);
        db.SymptomDefinitions.Add(new SymptomDefinition { ProfileId = owner.Id, Name = "Example" });
        db.SaveChanges();
        db.SymptomDefinitions.Add(new SymptomDefinition { ProfileId = owner.Id, Name = "Example" });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("NameIndex", error.InnerException!.Message);
    }

    [Fact]
    public async Task QueriesMedicationByDateAndUpdatesEncryptedValuesAsync()
    {
        using var store = await EncryptedDatabase.OpenAsync(FilePath, _password);
        await using var db = store.CreateContext();
        var profile = new Profile();
        var product = new Medication { ProfileId = profile.Id, GenericName = "Sample" };
        var date = new DateOnly(2026, 10, 23);
        var log = new LogRow
        {
            ProfileId = profile.Id, MedicationId = product.Id, Date = date, Time = new TimeOnly(10, 30),
            Dose = 1.25m, DoseUnit = MedicationDoseUnit.Mg, Route = RouteOfAdministration.Oral,
            EstimationInputs = [new DoseEstimationInput("Algorithm", "Input", 0.5m)],
            SourceApp = "Local", ExternalId = "Imported"
        };
        db.AddRange(profile, product, log);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var row = await db.MedicationLogs.SingleAsync(l => l.ProfileId == profile.Id && l.Date == date);
        Assert.Equal(log.Dose, row.Dose);
        Assert.Equal(product.GenericName, row.Snapshot!.GenericName);
        Assert.Equal(log.EstimationInputs, row.EstimationInputs);
        row.Dose = 2.5m;
        row.ExternalId = "Changed";
        await db.SaveChangesAsync();
        await using var next = store.CreateContext();
        var updated = await next.MedicationLogs.SingleAsync();
        Assert.Equal(2.5m, updated.Snapshot!.Quantity);
        Assert.Equal("Changed", updated.ExternalId);
        Assert.Equal(1, await next.Database.SqlQueryRaw<int>("""
            SELECT count(*) AS Value FROM MedicationLogs
            WHERE typeof(Dose) = 'blob' AND typeof(Route) = 'blob' AND typeof(Status) = 'blob'
            AND typeof(Date) = 'text' AND typeof(ProfileId) = 'text' AND typeof(UpdatedAt) = 'integer'
            """).SingleAsync());
    }

    [Fact]
    public async Task RoundTripsLedgerAndChunkedAttachmentAsync()
    {
        using var store = await EncryptedDatabase.OpenAsync(FilePath, _password);
        await using var db = store.CreateContext();
        var profile = new Profile();
        var product = new Medication
        {
            ProfileId = profile.Id, GenericName = "Sample", CommonRoutes = [RouteOfAdministration.Oral]
        };
        var lot = new InventoryLot { ProfileId = profile.Id, MedicationId = product.Id };
        lot.Record(new StockEntry(Guid.NewGuid(), DateTimeOffset.UtcNow, StockAction.Receipt, 2.50m));
        lot.Record(new StockEntry(Guid.NewGuid(), DateTimeOffset.UtcNow, StockAction.Use, 0.25m));
        var content = RandomNumberGenerator.GetBytes((16 << 20) + 1);
        db.AddRange(profile, product, LotRow.FromDomain(lot),
            new Attachment { MedicationId = product.Id, FileName = "sample", Content = content });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(product.CommonRoutes, (await db.Medications.SingleAsync()).CommonRoutes);
        Assert.Equal(lot.Entries.ToArray(), (await db.InventoryLots.SingleAsync()).ToDomain().Entries.ToArray());
        Assert.Equal(content, (await db.Attachments.SingleAsync()).Content);
    }
}
