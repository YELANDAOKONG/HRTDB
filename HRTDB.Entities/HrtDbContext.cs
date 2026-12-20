using HRTDB.Entities.Configurations;
using Models = HRTDB.Domain.Models;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;

namespace HRTDB.Entities;

/// <summary>
/// EF Core <see cref="DbContext"/> for the HRTDB SQLite database.
/// The caller is responsible for supplying <see cref="DbContextOptions{TContext}"/>
/// (e.g., configuring the SQLite connection string and any provider-specific options).
/// </summary>
public sealed partial class HrtDbContext : DbContext
{
    public HrtDbContext(DbContextOptions<HrtDbContext> options) : base(options) { }

    // ── DbSets ────────────────────────────────────────────────────────────────

    public DbSet<Profile> Profiles => Set<Profile>();

    public DbSet<Medication> Medications => Set<Medication>();
    public DbSet<MedicationLog> MedicationLogs => Set<MedicationLog>();

    public DbSet<LabMarker> LabMarkers => Set<LabMarker>();
    public DbSet<LabReport> LabReports => Set<LabReport>();
    public DbSet<LabItem> LabItems => Set<LabItem>();

    public DbSet<BodyMeasurementRecord> BodyMeasurementRecords => Set<BodyMeasurementRecord>();
    public DbSet<GeneralMeasurementRecord> GeneralMeasurementRecords => Set<GeneralMeasurementRecord>();
    public DbSet<JournalRecord> JournalRecords => Set<JournalRecord>();

    public DbSet<Models.MedicationPlan> MedicationPlans => Set<Models.MedicationPlan>();
    public DbSet<Models.PlanDose> PlanDoses => Set<Models.PlanDose>();
    public DbSet<Models.InventoryLot> InventoryLots => Set<Models.InventoryLot>();
    public DbSet<Models.MedicalEvent> MedicalEvents => Set<Models.MedicalEvent>();
    public DbSet<Models.SymptomDefinition> SymptomDefinitions => Set<Models.SymptomDefinition>();
    public DbSet<Models.SymptomRecord> SymptomRecords => Set<Models.SymptomRecord>();
    public DbSet<Models.Attachment> Attachments => Set<Models.Attachment>();
    public DbSet<Models.PersonalPkModel> PersonalPkModels => Set<Models.PersonalPkModel>();
    public DbSet<Models.PkParameter> PkParameters => Set<Models.PkParameter>();
    public DbSet<Models.PkObservation> PkObservations => Set<Models.PkObservation>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareMedicationChangesAsync(false, default).GetAwaiter().GetResult();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        await PrepareMedicationChangesAsync(true, cancellationToken);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private async Task PrepareMedicationChangesAsync(bool useAsync, CancellationToken cancellationToken)
    {
        PrepareRecords();
        await ValidateObservationsAsync(useAsync, cancellationToken);
        var changes = ChangeTracker.Entries<MedicationLog>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();
        var products = ChangeTracker.Entries<Medication>().ToDictionary(entry => entry.Entity.Id);
        foreach (var product in products.Values)
        {
            if (product.State is EntityState.Added or EntityState.Modified)
                product.Entity.CompoundInfo?.Validate();
        }

        var writes = changes.Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity).ToArray();
        var missing = writes.Select(log => log.MedicationId).Distinct()
            .Where(id => !products.ContainsKey(id)).ToArray();
        if (missing.Length > 0)
        {
            var medications = Medications.Where(product => missing.Contains(product.Id)).AsTracking();
            if (useAsync)
                await medications.LoadAsync(cancellationToken);
            else
                medications.Load();
        }

        foreach (var log in writes)
        {
            if (log.DeferredUntil <= log.ScheduledAt)
                throw new InvalidOperationException("Deferral must be later than the scheduled time.");
            var product = Medications.Local.FindEntry(log.MedicationId)?.Entity
                ?? throw new InvalidOperationException("Medication not found.");
            log.CaptureDose(product);
        }

        var startIds = changes.Where(entry => entry.Entity.Route is
                Domain.Enums.RouteOfAdministration.TransdermalPatch or Domain.Enums.RouteOfAdministration.Implant)
            .Select(entry => entry.Entity.StartEventId ?? entry.Entity.Id)
            .Distinct().ToArray();
        if (startIds.Length == 0) return;

        // Overlay pending edits so either endpoint can be corrected in the same save.
        var query = MedicationLogs.AsNoTracking().Where(log => startIds.Contains(log.Id)
            || (log.StartEventId.HasValue && startIds.Contains(log.StartEventId.Value)));
        var events = useAsync
            ? await query.ToDictionaryAsync(log => log.Id, cancellationToken)
            : query.ToDictionary(log => log.Id);
        foreach (var entry in changes)
        {
            if (entry.State == EntityState.Deleted)
                events.Remove(entry.Entity.Id);
            else
                events[entry.Entity.Id] = entry.Entity;
        }

        foreach (var removal in events.Values)
        {
            if (removal.StartEventId is not Guid id || !events.TryGetValue(id, out var start))
                continue;

            if (removal.Date < start.Date || (removal.Date == start.Date && removal.Time < start.Time))
                throw new InvalidOperationException("Removal cannot precede application or insertion.");
        }
    }

    // ── Configuration ─────────────────────────────────────────────────────────

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Apply all IEntityTypeConfiguration<T> classes in this assembly automatically.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HrtDbContext).Assembly);

        modelBuilder.ConfigureTracking();
        base.OnModelCreating(modelBuilder);
    }
}
