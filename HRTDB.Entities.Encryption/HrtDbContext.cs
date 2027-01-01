using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Entities.Encryption.Configurations;
using InventoryLot = HRTDB.Entities.Encryption.Entities.InventoryLot;
using MedicationLogEntity = HRTDB.Entities.Encryption.Entities.MedicationLog;

namespace HRTDB.Entities.Encryption;

/// <summary>SQLite context for an unlocked encrypted store. Filter on plaintext keys and dates only.</summary>
public sealed class HrtDbContext : DbContext
{
    private readonly StoreKeys _keys;

    internal HrtDbContext(DbContextOptions<HrtDbContext> options, StoreKeys keys) : base(options)
    {
        _keys = keys;
    }

    public DbSet<Profile> Profiles => Set<Profile>();

    public DbSet<Medication> Medications => Set<Medication>();
    public DbSet<MedicationLogEntity> MedicationLogs => Set<MedicationLogEntity>();

    public DbSet<LabMarker> LabMarkers => Set<LabMarker>();
    public DbSet<LabReport> LabReports => Set<LabReport>();
    public DbSet<LabItem> LabItems => Set<LabItem>();

    public DbSet<BodyMeasurementRecord> BodyMeasurementRecords => Set<BodyMeasurementRecord>();
    public DbSet<GeneralMeasurementRecord> GeneralMeasurementRecords => Set<GeneralMeasurementRecord>();
    public DbSet<JournalRecord> JournalRecords => Set<JournalRecord>();
    public DbSet<Milestone> Milestones => Set<Milestone>();

    public DbSet<MedicationTemplate> MedicationTemplates => Set<MedicationTemplate>();
    public DbSet<MedicationPlan> MedicationPlans => Set<MedicationPlan>();
    public DbSet<PlanDose> PlanDoses => Set<PlanDose>();
    public DbSet<InventoryLot> InventoryLots => Set<InventoryLot>();
    public DbSet<MedicalEvent> MedicalEvents => Set<MedicalEvent>();
    public DbSet<SymptomDefinition> SymptomDefinitions => Set<SymptomDefinition>();
    public DbSet<SymptomRecord> SymptomRecords => Set<SymptomRecord>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<EstimationPreference> EstimationPreferences => Set<EstimationPreference>();
    public DbSet<PkRouteAdjustment> PkRouteAdjustments => Set<PkRouteAdjustment>();
    public DbSet<PersonalPkModel> PersonalPkModels => Set<PersonalPkModel>();
    public DbSet<PkParameter> PkParameters => Set<PkParameter>();
    public DbSet<PkObservation> PkObservations => Set<PkObservation>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareMedicationChangesAsync(false, default).GetAwaiter().GetResult();
        FieldMapping.PrepareFields(this, _keys);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        await PrepareMedicationChangesAsync(true, cancellationToken);
        FieldMapping.PrepareFields(this, _keys);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private async Task PrepareMedicationChangesAsync(bool useAsync, CancellationToken cancellationToken)
    {
        TouchOwnedRecords();
        PrepareRecords();
        await PrepareProfileLinksAsync(useAsync, cancellationToken).ConfigureAwait(false);
        await ValidateModelChangesAsync(useAsync, cancellationToken).ConfigureAwait(false);
        await ValidateObservationsAsync(useAsync, cancellationToken).ConfigureAwait(false);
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
            Entry(log).Property<Guid>("PlanMedicationKey").CurrentValue = log.MedicationId.GetValueOrDefault();
            var product = log.MedicationId is Guid medicationId
                ? Medications.Local.FindEntry(medicationId)?.Entity ?? throw new InvalidOperationException("Medication not found.")
                : null;
            log.CaptureDose(product);
            log.Snapshot?.Validate();
        }

        var startIds = changes.Where(entry => entry.Entity.Route is
                Domain.Enums.RouteOfAdministration.TransdermalPatch or Domain.Enums.RouteOfAdministration.Implant)
            .Select(entry => entry.Entity.StartEventId ?? entry.Entity.Id)
            .Distinct().ToArray();
        if (startIds.Length == 0)
        {
            return;
        }

        // Overlay pending edits so either endpoint can be corrected in the same save.
        var query = MedicationLogs.AsNoTracking().Where(log => startIds.Contains(log.Id)
            || (log.StartEventId.HasValue && startIds.Contains(log.StartEventId.Value)));
        var events = useAsync
            ? await query.ToDictionaryAsync(log => log.Id, cancellationToken)
            : query.ToDictionary(log => log.Id);
        foreach (var entry in changes)
        {
            if (entry.State == EntityState.Deleted)
            {
                events.Remove(entry.Entity.Id);
            }
            else
            {
                events[entry.Entity.Id] = entry.Entity;
            }
        }

        foreach (var removal in events.Values)
        {
            if (removal.StartEventId is not Guid id || !events.TryGetValue(id, out var start))
            {
                continue;
            }

            if (removal.Date < start.Date || (removal.Date == start.Date && removal.Time < start.Time))
            {
                throw new InvalidOperationException("Removal cannot precede application or insertion.");
            }
        }
    }

    private async Task PrepareProfileLinksAsync(bool useAsync, CancellationToken cancellationToken)
    {
        await InheritProfileAsync(MedicationPlans, (PlanDose dose) => dose.PlanId, plan => plan.ProfileId,
            useAsync, cancellationToken).ConfigureAwait(false);
        await InheritProfileAsync(LabReports, (LabItem item) => item.ReportId, report => report.ProfileId,
            useAsync, cancellationToken).ConfigureAwait(false);

        await InheritProfileAsync(PersonalPkModels, (PkRouteAdjustment a) => a.ModelId, m => m.ProfileId,
            useAsync, cancellationToken).ConfigureAwait(false);
        var preferences = ChangeTracker.Entries<EstimationPreference>()
            .Where(entry => NeedsLink(entry, nameof(EstimationPreference.MarkerId))).ToArray();
        var items = ChangeTracker.Entries<LabItem>().Where(entry => NeedsLink(entry, nameof(LabItem.MarkerId))).ToArray();
        var models = ChangeTracker.Entries<PersonalPkModel>()
            .Where(entry => NeedsLink(entry, nameof(PersonalPkModel.MarkerId))).ToArray();
        await LoadLinkTargetsAsync(LabMarkers, items.Select(entry => entry.Entity.MarkerId)
            .Concat(models.Select(entry => entry.Entity.MarkerId).Concat(preferences.Select(entry => entry.Entity.MarkerId))
                .OfType<Guid>()), useAsync, cancellationToken).ConfigureAwait(false);

        foreach (var entry in items)
        {
            entry.Property<Guid>(ProfileOwnership.MarkerScopeId).CurrentValue = GetMarkerScope(entry.Entity.MarkerId);
        }
        foreach (var entry in models.Cast<EntityEntry>().Concat(preferences))
        {
            var markerId = (Guid?)entry.Property(nameof(PersonalPkModel.MarkerId)).CurrentValue;
            entry.Property(ProfileOwnership.MarkerScopeId).CurrentValue =
                markerId.HasValue ? GetMarkerScope(markerId.Value) : Guid.Empty;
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

    // Owned collection edits alone do not mark their parent as modified in EF.
    private void TouchOwnedRecords()
    {
        var owners = new HashSet<(Type, Guid)>();
        foreach (var entry in ChangeTracker.Entries().Where(e => e.Metadata.IsOwned() &&
                     e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var type = entry.Metadata;
            while (type.FindOwnership() is { } ownership)
            {
                type = ownership.PrincipalEntityType;
            }
            owners.Add((type.ClrType, (Guid)entry.Property("OwnerId").CurrentValue!));
        }
        if (owners.Count == 0)
        {
            return;
        }

        foreach (var entry in ChangeTracker.Entries<TrackedRecord>().Where(e => e.State == EntityState.Unchanged &&
            owners.Contains((e.Metadata.ClrType, e.Entity.Id))).ToArray())
        {
            entry.Property(e => e.UpdatedAt).IsModified = true;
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
                if (record.CreatedAt == default)
                {
                    record.CreatedAt = now;
                }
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
                    {
                        throw new ArgumentException("Invalid plan dates.");
                    }

                    break;
                case PlanDose dose:
                    if (!dose.HasValidRecurrence())
                    {
                        throw new ArgumentException("Invalid recurrence.");
                    }
                    dose.Dose.Validate();
                    break;
                case MedicationTemplate template:
                    Require(template.Name);
                    template.Dose.Validate();
                    break;
                case MedicationLog log:
                    log.ValidateDetails();
                    if (log.InventoryLotId.HasValue && (log.Status != MedicationStatus.Completed ||
                        log.StartEventId.HasValue || !log.MedicationId.HasValue))
                    {
                        throw new ArgumentException("Inventory usage requires a completed medication administration.");
                    }
                    break;
                case LabReport report when !report.HasValidSource():
                    throw new ArgumentException("Invalid report source.");
                case InventoryLot lot:
                    if (lot.LowStockThreshold < 0 || lot.OpenedOn > lot.ExpiresOn ||
                        lot.Entries.DistinctBy(item => item.Id).Count() != lot.Entries.Count)
                    {
                        throw new ArgumentException("Invalid inventory lot.");
                    }

                    _ = lot.ToDomain().Remaining;
                    break;
                case MedicalEvent medical:
                    Require(medical.Title);
                    if (medical.Date == default || medical.EndDate < medical.Date)
                    {
                        throw new ArgumentException("Invalid medical event dates.");
                    }

                    break;
                case SymptomDefinition symptom:
                    Require(symptom.Name);
                    break;
                case SymptomRecord observation:
                    if (observation.StartedAt == default || observation.EndedAt < observation.StartedAt ||
                        observation.Severity is < 0 or > 10)
                    {
                        throw new ArgumentException("Invalid symptom interval or severity.");
                    }

                    if (NeedsLink(entry, nameof(SymptomRecord.JournalRecordId)))
                    {
                        entry.Property<Guid?>(ProfileOwnership.JournalProfileId).CurrentValue =
                            observation.JournalRecordId.HasValue ? observation.ProfileId : null;
                    }
                    break;
                case Attachment file:
                    if (file.Content.Length == 0)
                    {
                        throw new ArgumentException("Attachment content is required.");
                    }
                    Require(file.FileName, file.ContentType);
                    break;
                case PersonalPkModel model when !model.HasValidDefinition():
                    throw new ArgumentException("Invalid model definition or incomplete fit metadata.");
                case EstimationPreference preference when !preference.HasValidSettings():
                    throw new ArgumentException("Invalid estimation preference.");
                case PkRouteAdjustment adjustment:
                    if (!adjustment.HasValidSettings())
                    {
                        throw new ArgumentException("Invalid route adjustment.");
                    }
                    entry.Property("CanonicalCode").CurrentValue = PkRouteAdjustment.NormalizeCode(adjustment.CompoundCode);
                    break;
                case PkParameter parameter:
                    if (!parameter.IsValid())
                    {
                        throw new ArgumentException("Invalid parameter dimensions or incomplete values.");
                    }
                    break;
                case PkObservation point:
                    Require(point.Unit);
                    if (point.CollectedAt == default)
                    {
                        throw new ArgumentException("A fit observation requires a collection time.");
                    }

                    break;
                case Profile profile when profile.Height is <= 0 || profile.Weight is <= 0 ||
                    profile.Height.HasValue != profile.HeightUnit.HasValue ||
                    profile.Weight.HasValue != profile.WeightUnit.HasValue:
                    throw new ArgumentException("Profile measurements require positive values and matching units.", nameof(profile));
                case BodyMeasurementRecord body:
                    if (!body.HasValidMeasurements())
                    {
                        throw new ArgumentException("Measurements require positive values and matching units.");
                    }
                    break;
                case JournalRecord journal when journal.MoodScore is < 0 or > 1:
                    throw new ArgumentException("Mood must be between zero and one.");
                case Milestone milestone when string.IsNullOrWhiteSpace(milestone.Name):
                    throw new ArgumentException("Milestone name is required.", nameof(milestone));
                case LabMarker marker:
                    Require(marker.Code, marker.DisplayName);
                    if (marker.DefaultUnit.HasValue == !string.IsNullOrWhiteSpace(marker.CustomUnit))
                    {
                        throw new ArgumentException("Specify one built-in or custom marker unit.");
                    }

                    if (entry.State == EntityState.Added)
                    {
                        entry.Property<Guid>(ProfileOwnership.MarkerScopeId).CurrentValue = marker.ProfileId ?? Guid.Empty;
                    }
                    break;
                case Medication medication when medication.PatchReleaseMcgPerDay is <= 0:
                    throw new ArgumentException("Invalid patch release rate.");
                case LabItem item:
                    if (item.Value.HasValue ? item.Unit == null && string.IsNullOrWhiteSpace(item.ReportedUnit)
                        : string.IsNullOrWhiteSpace(item.ReportedValue))
                    {
                        throw new ArgumentException("A laboratory result requires a reported value or a measurement with a unit.");
                    }
                    if (item.DetectionLimit < 0 || item.QuantificationLimit < 0 ||
                        item.DetectionLimit > item.QuantificationLimit || item.RefRangeLow > item.RefRangeHigh)
                    {
                        throw new ArgumentException("Invalid laboratory limits.");
                    }

                    if (item.CalibrationReview == CalibrationReview.Reviewed &&
                        entry.State == EntityState.Modified && !entry.Property(nameof(item.CalibrationReview)).IsModified &&
                        (entry.Property(nameof(item.Value)).IsModified || entry.Property(nameof(item.Unit)).IsModified ||
                         entry.Property(nameof(item.MarkerId)).IsModified || entry.Property(nameof(item.ReportedUnit)).IsModified))
                    {
                        item.CalibrationReview = CalibrationReview.Unreviewed;
                    }

                    if (item.CalibrationReview == CalibrationReview.Unreviewed)
                    {
                        item.ReviewedAt = null;
                    }
                    else if (entry.Property(nameof(item.CalibrationReview)).IsModified || item.ReviewedAt == null)
                    {
                        item.ReviewedAt = now;
                    }

                    break;
            }
        }
    }

    private async Task ValidateModelChangesAsync(bool useAsync, CancellationToken cancellationToken)
    {
        var changes = ChangeTracker.Entries<TrackedRecord>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        var models = changes.Where(e => e.Entity is PersonalPkModel).ToArray();
        var children = changes.Where(e => e.Entity is PkParameter or PkObservation or PkRouteAdjustment).ToArray();
        var prefs = changes.Where(e => e.Entity is EstimationPreference && e.State != EntityState.Deleted)
            .Select(e => (EstimationPreference)e.Entity).ToArray();
        var changedMarkers = changes.Where(e => e.Entity is LabItem && e.State == EntityState.Modified &&
            e.Property(nameof(LabItem.MarkerId)).IsModified).Select(e => e.Entity.Id).ToArray();
        if (changedMarkers.Length > 0)
        {
            var links = PkObservations.Where(o => changedMarkers.Contains(o.LabItemId));
            if (useAsync ? await links.AnyAsync(cancellationToken).ConfigureAwait(false) : links.Any())
            {
                throw new InvalidOperationException("A result used for a fit must retain its marker.");
            }
        }
        if (models.Length + children.Length + prefs.Length == 0)
        {
            return;
        }

        var ids = models.Select(e => e.Entity.Id).ToHashSet();
        var series = models.Select(e => ((PersonalPkModel)e.Entity).SeriesId).ToArray();
        var affected = prefs.Select(p => p.PersonalPkModelId).OfType<Guid>().ToHashSet();
        affected.UnionWith(ids);
        foreach (var child in children)
        {
            var key = child.Property<Guid>(nameof(PkParameter.ModelId));
            affected.Add(key.CurrentValue);
            affected.Add(key.OriginalValue);
            if (child.State == EntityState.Modified && key.IsModified)
            {
                throw new InvalidOperationException("A model child cannot move between revisions.");
            }
        }

        var query = PersonalPkModels.AsNoTracking().IgnoreAutoIncludes()
            .Where(m => affected.Contains(m.Id) || series.Contains(m.SeriesId));
        var saved = useAsync ? await query.ToListAsync(cancellationToken).ConfigureAwait(false) : query.ToList();
        var deleting = changes.Where(e => e.Entity is Profile && e.State == EntityState.Deleted)
            .Select(e => e.Entity.Id).ToHashSet();
        var frozen = saved.Where(m => m.FittedAt.HasValue && !deleting.Contains(m.ProfileId))
            .Select(m => m.Id).ToHashSet();
        if (children.Any(e => frozen.Contains(e.Property<Guid>(nameof(PkParameter.ModelId)).CurrentValue)))
        {
            throw new InvalidOperationException("Create a new revision to change a fitted model.");
        }

        var current = saved.ToDictionary(m => m.Id);
        foreach (var entry in models)
        {
            var model = (PersonalPkModel)entry.Entity;
            if (frozen.Contains(model.Id) && (entry.State == EntityState.Deleted ||
                entry.Properties.Any(p => p.IsModified && p.Metadata.Name is not
                    (nameof(model.Notes) or nameof(model.ArchivedAt) or nameof(model.UpdatedAt)))))
            {
                throw new InvalidOperationException("A fitted revision can only be annotated or archived.");
            }
            if (entry.State == EntityState.Deleted)
            {
                current.Remove(model.Id);
                continue;
            }
            if (saved.Any(m => m.SeriesId == model.SeriesId && (m.ProfileId != model.ProfileId || m.TargetId != model.TargetId)))
            {
                throw new InvalidOperationException("Each model series belongs to one profile and target.");
            }
            current[model.Id] = model;
        }
        if (current.Values.GroupBy(m => m.SeriesId).Any(g => g.DistinctBy(m => (m.ProfileId, m.TargetId)).Skip(1).Any()))
        {
            throw new InvalidOperationException("Each model series belongs to one profile and target.");
        }

        var changedPreferences = changes.Where(e => e.Entity is EstimationPreference).Select(e => e.Entity.Id).ToArray();
        var related = EstimationPreferences.AsNoTracking().Where(p => p.PersonalPkModelId.HasValue &&
            ids.Contains(p.PersonalPkModelId.Value) && !changedPreferences.Contains(p.Id));
        var other = useAsync ? await related.ToListAsync(cancellationToken).ConfigureAwait(false) : related.ToList();
        foreach (var preference in prefs.Concat(other))
        {
            var selected = preference.PersonalPkModelId is { } id ? current.GetValueOrDefault(id) : null;
            if (!preference.Matches(selected))
            {
                throw new InvalidOperationException("Select a matching model revision before saving preferences.");
            }
        }
    }

    private async Task ValidateObservationsAsync(bool useAsync, CancellationToken cancellationToken)
    {
        var points = ChangeTracker.Entries<PkObservation>()
            .Where(e => NeedsLink(e, nameof(PkObservation.LabItemId)) || NeedsLink(e, nameof(PkObservation.ModelId)))
            .ToArray();
        if (points.Length == 0)
        {
            return;
        }

        await LoadLinkTargetsAsync(LabItems, points.Select(p => p.Entity.LabItemId), useAsync, cancellationToken)
            .ConfigureAwait(false);
        await LoadLinkTargetsAsync(PersonalPkModels, points.Select(p => p.Entity.ModelId), useAsync, cancellationToken)
            .ConfigureAwait(false);

        var reports = points.Select(p => LabItems.Local.FindEntry(p.Entity.LabItemId)?.Entity.ReportId).OfType<Guid>();
        await LoadLinkTargetsAsync(LabReports, reports, useAsync, cancellationToken).ConfigureAwait(false);

        foreach (var point in points)
        {
            var item = LabItems.Local.FindEntry(point.Entity.LabItemId)?.Entity;
            var model = PersonalPkModels.Local.FindEntry(point.Entity.ModelId)?.Entity;
            if (item == null || model == null || model.FittedAt is null || item.MarkerId != model.MarkerId ||
                item.CalibrationReview == CalibrationReview.Excluded || item.ArchivedAt.HasValue ||
                LabReports.Local.FindEntry(item.ReportId)?.Entity.ArchivedAt.HasValue != false || !item.Value.HasValue)
            {
                throw new ArgumentException("Fit inputs require an eligible numeric result for the model marker.");
            }

            point.Property<Guid>(ProfileOwnership.ProfileId).CurrentValue = model.ProfileId;
        }
    }

    private static void Require(params string[] fields)
    {
        if (fields.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Required text cannot be empty.");
        }
    }

    // ── Configuration ─────────────────────────────────────────────────────────

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite can compare and sort integer instants without storing an offset.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Owned<DoseDefinition>();
        modelBuilder.Owned<AdministrationDetails>();
        modelBuilder.Owned<AdministrationSite>();
        modelBuilder.Owned<DeviceContent>();
        modelBuilder.Owned<GelDetails>();
        modelBuilder.Owned<SublingualDetails>();
        modelBuilder.Owned<PatchDetails>();
        modelBuilder.Owned<DoseSnapshot>();
        modelBuilder.Owned<IngredientDose>();
        modelBuilder.Owned<CompoundInfo>();
        modelBuilder.Owned<ActiveIngredient>();
        modelBuilder.Owned<IngredientAmount>();
        // Apply all IEntityTypeConfiguration<T> classes in this assembly automatically.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HrtDbContext).Assembly);

        modelBuilder.ConfigureTracking();
        FieldMapping.Configure(modelBuilder, _keys);
        base.OnModelCreating(modelBuilder);
    }
}
