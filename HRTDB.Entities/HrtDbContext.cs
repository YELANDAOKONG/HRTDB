using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;

namespace HRTDB.Entities;

/// <summary>
/// EF Core <see cref="DbContext"/> for the HRTDB SQLite database.
/// The caller is responsible for supplying <see cref="DbContextOptions{TContext}"/>
/// (e.g., configuring the SQLite connection string and any provider-specific options).
/// </summary>
public sealed class HrtDbContext : DbContext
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

    // ── Configuration ─────────────────────────────────────────────────────────

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Apply all IEntityTypeConfiguration<T> classes in this assembly automatically.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HrtDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
