using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Entities.Configurations;
using MedicationLogEntity = HRTDB.Entities.Entities.MedicationLog;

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
    public DbSet<MedicationLogEntity> MedicationLogs => Set<MedicationLogEntity>();

    public DbSet<LabMarker> LabMarkers => Set<LabMarker>();
    public DbSet<LabReport> LabReports => Set<LabReport>();
    public DbSet<LabItem> LabItems => Set<LabItem>();

    public DbSet<BodyMeasurementRecord> BodyMeasurementRecords => Set<BodyMeasurementRecord>();
    public DbSet<GeneralMeasurementRecord> GeneralMeasurementRecords => Set<GeneralMeasurementRecord>();
    public DbSet<JournalRecord> JournalRecords => Set<JournalRecord>();

    public DbSet<MedicationPlan> MedicationPlans => Set<MedicationPlan>();
    public DbSet<PlanDose> PlanDoses => Set<PlanDose>();
    public DbSet<InventoryLot> InventoryLots => Set<InventoryLot>();
    public DbSet<MedicalEvent> MedicalEvents => Set<MedicalEvent>();
    public DbSet<SymptomDefinition> SymptomDefinitions => Set<SymptomDefinition>();
    public DbSet<SymptomRecord> SymptomRecords => Set<SymptomRecord>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<PersonalPkModel> PersonalPkModels => Set<PersonalPkModel>();
    public DbSet<PkParameter> PkParameters => Set<PkParameter>();
    public DbSet<PkObservation> PkObservations => Set<PkObservation>();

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
        await PrepareProfileLinksAsync(useAsync, cancellationToken).ConfigureAwait(false);
        await ValidateObservationsAsync(useAsync, cancellationToken);
        var changes = ChangeTracker.Entries<MedicationLogEntity>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();
        foreach (var product in ChangeTracker.Entries<Medication>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            product.Entity.CompoundInfo?.Validate();
        }

        var writes = changes.Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity).ToArray();
        await LoadLinkTargetsAsync(Medications, writes.Where(log => log.MedicationId.HasValue)
            .Select(log => log.MedicationId.GetValueOrDefault()), useAsync, cancellationToken).ConfigureAwait(false);

        foreach (var log in writes)
        {
            if (log.DeferredUntil <= log.ScheduledAt)
            {
                throw new InvalidOperationException("Deferral must be later than the scheduled time.");
            }

            var product = log.MedicationId is Guid medicationId
                ? Medications.Local.FindEntry(medicationId)?.Entity ?? throw new InvalidOperationException("Medication not found.")
                : null;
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

    private async Task PrepareProfileLinksAsync(bool useAsync, CancellationToken cancellationToken)
    {
        await InheritProfileAsync(MedicationPlans, (PlanDose dose) => dose.PlanId, plan => plan.ProfileId,
            useAsync, cancellationToken).ConfigureAwait(false);
        await InheritProfileAsync(LabReports, (LabItem item) => item.ReportId, report => report.ProfileId,
            useAsync, cancellationToken).ConfigureAwait(false);

        var items = ChangeTracker.Entries<LabItem>().Where(entry => NeedsLink(entry, nameof(LabItem.MarkerId))).ToArray();
        var models = ChangeTracker.Entries<PersonalPkModel>()
            .Where(entry => NeedsLink(entry, nameof(PersonalPkModel.MarkerId))).ToArray();
        await LoadLinkTargetsAsync(LabMarkers, items.Select(entry => entry.Entity.MarkerId)
            .Concat(models.Select(entry => entry.Entity.MarkerId)), useAsync, cancellationToken).ConfigureAwait(false);

        foreach (var entry in items)
        {
            entry.Property<Guid>(ProfileOwnership.MarkerScopeId).CurrentValue = GetMarkerScope(entry.Entity.MarkerId);
        }
        foreach (var entry in models)
        {
            entry.Property<Guid>(ProfileOwnership.MarkerScopeId).CurrentValue = GetMarkerScope(entry.Entity.MarkerId);
        }

        Guid GetMarkerScope(Guid markerId) => LabMarkers.Local.FindEntry(markerId)?.Entity.ProfileId ?? Guid.Empty;
    }

    private async Task InheritProfileAsync<TChild, TParent>(DbSet<TParent> parents,
        Func<TChild, Guid> parentId, Func<TParent, Guid> profileId, bool useAsync, CancellationToken cancellationToken)
        where TChild : TrackedRecord where TParent : TrackedRecord
    {
        // Child inserts can supply just a parent ID; resolve it before saving the composite foreign key.
        var children = ChangeTracker.Entries<TChild>().Where(entry => entry.State == EntityState.Added).ToArray();
        await LoadLinkTargetsAsync(parents, children.Select(entry => parentId(entry.Entity)), useAsync, cancellationToken)
            .ConfigureAwait(false);

        foreach (var entry in children)
        {
            var parent = parents.Local.FindEntry(parentId(entry.Entity))?.Entity
                ?? throw new InvalidOperationException("A child record requires an existing parent.");
            entry.Property<Guid>(ProfileOwnership.ProfileId).CurrentValue = profileId(parent);
        }
    }

    private static bool NeedsLink(EntityEntry entry, string property) =>
        entry.State == EntityState.Added || (entry.State == EntityState.Modified && entry.Property(property).IsModified);

    private static async Task LoadLinkTargetsAsync<TEntity>(DbSet<TEntity> entities, IEnumerable<Guid> ids,
        bool useAsync, CancellationToken cancellationToken) where TEntity : TrackedRecord
    {
        var missing = ids.Distinct().Where(id => entities.Local.FindEntry(id) is null).ToArray();
        if (missing.Length == 0)
        {
            return;
        }

        var query = entities.IgnoreAutoIncludes().AsTracking().Where(entity => missing.Contains(entity.Id));
        if (useAsync)
        {
            await query.LoadAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            query.Load();
        }
    }

    private void PrepareRecords()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<TrackedRecord>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified).ToArray())
        {
            if (entry.Metadata.FindProperty(ProfileOwnership.ProfileId) is { } ownership && !ownership.IsShadowProperty() &&
                entry.Property(ownership.Name).CurrentValue is Guid profileId && profileId == Guid.Empty)
            {
                throw new InvalidOperationException("A personal record requires a profile ID.");
            }

            var record = entry.Entity;
            if (entry.State == EntityState.Added)
            {
                if (record.CreatedAt == default) record.CreatedAt = now;
            }
            else
            {
                entry.Property(r => r.CreatedAt).IsModified = false;
            }
            record.UpdatedAt = entry.State == EntityState.Modified && record.UpdatedAt >= now
                ? record.UpdatedAt.AddTicks(1)
                : now;
            switch (record)
            {
                case MedicationPlan plan:
                    Require(plan.Name);
                    if (plan.StartsOn == default || plan.EndsOn < plan.StartsOn)
                        throw new ArgumentException("Invalid plan dates.");
                    break;
                case PlanDose dose:
                    if (dose.IntervalDays < 1 || dose.Quantity <= 0 || dose.EffectiveThrough < dose.EffectiveFrom ||
                        dose.Weekdays.Any(d => !Enum.IsDefined(d)))
                        throw new ArgumentException("Invalid plan dose or recurrence.");
                    break;
                case MedicationLog { PlanDoseId: not null } log when log.ScheduledAt is null || log.ScheduledDose is null:
                    throw new ArgumentException("A linked dose requires its scheduled time and quantity.", nameof(log));
                case InventoryLot lot:
                    if (lot.LowStockThreshold < 0 || lot.OpenedOn > lot.ExpiresOn ||
                        lot.Entries.DistinctBy(item => item.Id).Count() != lot.Entries.Count)
                        throw new ArgumentException("Invalid inventory lot.");
                    _ = lot.Remaining;
                    break;
                case MedicalEvent medical:
                    Require(medical.Title);
                    if (medical.Date == default || medical.EndDate < medical.Date)
                        throw new ArgumentException("Invalid medical event dates.");
                    break;
                case SymptomDefinition symptom:
                    Require(symptom.Name);
                    break;
                case SymptomRecord observation:
                    if (observation.StartedAt == default || observation.EndedAt < observation.StartedAt ||
                        observation.Severity is < 0 or > 10)
                        throw new ArgumentException("Invalid symptom interval or severity.");
                    if (NeedsLink(entry, nameof(SymptomRecord.JournalRecordId)))
                    {
                        entry.Property<Guid?>(ProfileOwnership.JournalProfileId).CurrentValue =
                            observation.JournalRecordId.HasValue ? observation.ProfileId : null;
                    }
                    break;
                case Attachment file:
                    Require(file.FileName, file.ContentType);
                    break;
                case PersonalPkModel model:
                    Require(model.ModelName, model.ModelVersion);
                    if (model.Revision < 1 || model.FittedAt.HasValue != !string.IsNullOrWhiteSpace(model.FitMethod))
                        throw new ArgumentException("Invalid revision or incomplete fit metadata.");
                    break;
                case PkParameter parameter:
                    Require(parameter.Name, parameter.Unit);
                    break;
                case PkObservation point:
                    Require(point.Unit);
                    if (point.CollectedAt == default)
                        throw new ArgumentException("A fit observation requires a collection time.");
                    break;
                case Profile profile when profile.Height is <= 0 || profile.Weight is <= 0 ||
                    profile.Height.HasValue != profile.HeightUnit.HasValue ||
                    profile.Weight.HasValue != profile.WeightUnit.HasValue:
                    throw new ArgumentException("Profile measurements require positive values and matching units.", nameof(profile));
                case BodyMeasurementRecord body:
                    decimal?[] sizes = [body.Bust, body.Underbust, body.Waist, body.Hips];
                    if (sizes.Any(v => v.HasValue) != body.CircumferenceUnit.HasValue ||
                        sizes.Any(v => v <= 0) || body.Height <= 0 || body.Weight <= 0 ||
                        body.Height.HasValue != body.HeightUnit.HasValue || body.Weight.HasValue != body.WeightUnit.HasValue ||
                        !(body.Height.HasValue || body.Weight.HasValue || body.CircumferenceUnit.HasValue))
                        throw new ArgumentException("Measurements need positive values and matching units.");
                    break;
                case JournalRecord journal when journal.MoodScore is < 0 or > 1:
                    throw new ArgumentException("Mood must be between zero and one.");
                case LabMarker marker:
                    Require(marker.Code, marker.DisplayName);
                    if (marker.DefaultUnit.HasValue == !string.IsNullOrWhiteSpace(marker.CustomUnit))
                        throw new ArgumentException("Specify one built-in or custom marker unit.");
                    if (entry.State == EntityState.Added)
                    {
                        entry.Property<Guid>(ProfileOwnership.MarkerScopeId).CurrentValue = marker.ProfileId ?? Guid.Empty;
                    }
                    break;
                case LabItem item:
                    if (item.DetectionLimit < 0 || item.QuantificationLimit < 0 ||
                        item.DetectionLimit > item.QuantificationLimit || item.RefRangeLow > item.RefRangeHigh)
                        throw new ArgumentException("Invalid laboratory limits.");
                    if (item.CalibrationReview == CalibrationReview.Reviewed &&
                        entry.State == EntityState.Modified && !entry.Property(nameof(item.CalibrationReview)).IsModified &&
                        (entry.Property(nameof(item.Value)).IsModified || entry.Property(nameof(item.Unit)).IsModified ||
                         entry.Property(nameof(item.MarkerId)).IsModified || entry.Property(nameof(item.ReportedUnit)).IsModified))
                        item.CalibrationReview = CalibrationReview.Unreviewed;
                    if (item.CalibrationReview == CalibrationReview.Unreviewed)
                        item.ReviewedAt = null;
                    else if (entry.Property(nameof(item.CalibrationReview)).IsModified || item.ReviewedAt == null)
                        item.ReviewedAt = now;
                    break;
            }
        }
    }

    private async Task ValidateObservationsAsync(bool useAsync, CancellationToken cancellationToken)
    {
        var points = ChangeTracker.Entries<PkObservation>()
            .Where(e => NeedsLink(e, nameof(PkObservation.LabItemId)) || NeedsLink(e, nameof(PkObservation.ModelId)))
            .ToArray();
        if (points.Length == 0) return;

        await LoadLinkTargetsAsync(LabItems, points.Select(p => p.Entity.LabItemId), useAsync, cancellationToken)
            .ConfigureAwait(false);
        await LoadLinkTargetsAsync(PersonalPkModels, points.Select(p => p.Entity.ModelId), useAsync, cancellationToken)
            .ConfigureAwait(false);

        foreach (var point in points)
        {
            var item = LabItems.Local.FindEntry(point.Entity.LabItemId)?.Entity;
            var model = PersonalPkModels.Local.FindEntry(point.Entity.ModelId)?.Entity;
            if (item == null || model == null || item.MarkerId != model.MarkerId ||
                item.CalibrationReview == CalibrationReview.Excluded || item.ArchivedAt.HasValue ||
                !item.Value.HasValue)
                throw new ArgumentException("Fit inputs require an eligible numeric result for the model marker.");

            point.Property<Guid>(ProfileOwnership.ProfileId).CurrentValue = model.ProfileId;
        }
    }

    private static void Require(params string[] fields)
    {
        if (fields.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Required text cannot be empty.");
    }

    // ── Configuration ─────────────────────────────────────────────────────────

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite can compare and sort integer instants without storing an offset.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Apply all IEntityTypeConfiguration<T> classes in this assembly automatically.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HrtDbContext).Assembly);

        modelBuilder.ConfigureTracking();
        base.OnModelCreating(modelBuilder);
    }
}
