using HRTDB.Domain.Enums;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Models = HRTDB.Domain.Models;

namespace HRTDB.Entities;

public sealed partial class HrtDbContext
{
    private void PrepareRecords()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<Models.TrackedRecord>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified).ToArray())
        {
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
                case Models.MedicationPlan plan:
                    Require(plan.Name);
                    TimeZoneInfo.FindSystemTimeZoneById(plan.TimeZoneId);
                    if (plan.StartsOn == default || plan.EndsOn < plan.StartsOn)
                        throw new ArgumentException("Invalid plan dates.");
                    break;
                case Models.PlanDose dose:
                    if (dose.IntervalDays < 1 || dose.Quantity <= 0 || dose.EffectiveThrough < dose.EffectiveFrom ||
                        dose.Weekdays.Any(d => !Enum.IsDefined(d)))
                        throw new ArgumentException("Invalid plan dose or recurrence.");
                    break;
                case MedicationLog log when log.PlanDoseId.HasValue:
                    if (!log.ScheduledAt.HasValue || !log.ScheduledDose.HasValue)
                        throw new ArgumentException("A linked dose requires its scheduled time and quantity.");
                    log.ScheduledAt = log.ScheduledAt.Value.ToUniversalTime();
                    break;
                case Models.InventoryLot lot:
                    Require(lot.BatchNumber);
                    if (lot.LowStockThreshold < 0 || lot.OpenedOn > lot.ExpiresOn ||
                        lot.Entries.DistinctBy(item => item.Id).Count() != lot.Entries.Count)
                        throw new ArgumentException("Invalid inventory lot.");
                    _ = lot.Remaining;
                    break;
                case Models.MedicalEvent medical:
                    Require(medical.Title);
                    if (medical.Date == default || medical.EndDate < medical.Date)
                        throw new ArgumentException("Invalid medical event dates.");
                    break;
                case Models.SymptomDefinition symptom:
                    Require(symptom.Name);
                    break;
                case Models.SymptomRecord observation:
                    if (observation.StartedAt == default || observation.EndedAt < observation.StartedAt ||
                        observation.Severity is < 0 or > 10)
                        throw new ArgumentException("Invalid symptom interval or severity.");
                    break;
                case Models.Attachment file:
                    Require(file.FileName, file.ContentType);
                    break;
                case Models.PersonalPkModel model:
                    Require(model.ModelName, model.ModelVersion);
                    if (model.Revision < 1 || model.FittedAt.HasValue != !string.IsNullOrWhiteSpace(model.FitMethod))
                        throw new ArgumentException("Invalid revision or incomplete fit metadata.");
                    break;
                case Models.PkParameter parameter:
                    Require(parameter.Name, parameter.Unit);
                    break;
                case Models.PkObservation point:
                    Require(point.Unit);
                    if (point.CollectedAt == default)
                        throw new ArgumentException("A fit observation requires a collection time.");
                    break;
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
        var points = ChangeTracker.Entries<Models.PkObservation>()
            .Where(e => e.State == EntityState.Added || e.Property(p => p.LabItemId).IsModified ||
                        e.Property(p => p.ModelId).IsModified)
            .Select(e => e.Entity).ToArray();
        if (points.Length == 0) return;

        var itemIds = points.Select(p => p.LabItemId).Distinct().ToArray();
        var modelIds = points.Select(p => p.ModelId).Distinct().ToArray();
        var items = LabItems.AsTracking().Where(i => itemIds.Contains(i.Id));
        var models = PersonalPkModels.IgnoreAutoIncludes().AsTracking().Where(m => modelIds.Contains(m.Id));
        if (useAsync)
        {
            await items.LoadAsync(cancellationToken);
            await models.LoadAsync(cancellationToken);
        }
        else
        {
            items.Load();
            models.Load();
        }

        foreach (var point in points)
        {
            var item = LabItems.Local.FindEntry(point.LabItemId)?.Entity;
            var model = PersonalPkModels.Local.FindEntry(point.ModelId)?.Entity;
            if (item == null || model == null || item.MarkerId != model.MarkerId ||
                item.CalibrationReview == CalibrationReview.Excluded || item.ArchivedAt.HasValue ||
                !item.Value.HasValue)
                throw new ArgumentException("Fit inputs require an eligible numeric result for the model marker.");
        }
    }

    private static void Require(params string[] fields)
    {
        if (fields.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Required text cannot be empty.");
    }
}
