using HRTDB.Data.Models;
using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Data.Serialization;

internal static class DataSnapshotValidator
{
    public static void Validate(DataSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        try
        {
            ValidateRecords(snapshot);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        {
            throw new InvalidDataException("Invalid record in the data snapshot.", error);
        }
    }

    private static void ValidateRecords(DataSnapshot snapshot)
    {
        if (snapshot.GeneralVersion is null || snapshot.GeneralVersion is not
            { Major: 0, Minor: 0, Patch: 0, Revision: 0 })
        {
            throw new InvalidDataException("Only data protocol version 0.0.0.0 is supported.");
        }

        var profiles = Index(snapshot.Profiles, nameof(snapshot.Profiles));
        foreach (var profile in snapshot.Profiles)
        {
            if (profile.Height is <= 0 || profile.Weight is <= 0 ||
                profile.Height.HasValue != profile.HeightUnit.HasValue ||
                profile.Weight.HasValue != profile.WeightUnit.HasValue)
            {
                throw new InvalidDataException("Profile measurements require positive values and matching units.");
            }
        }

        var medications = Index(snapshot.Medications, nameof(snapshot.Medications));
        var plans = Index(snapshot.MedicationPlans, nameof(snapshot.MedicationPlans));
        var lots = Index(snapshot.InventoryLots, nameof(snapshot.InventoryLots));
        var markers = Index(snapshot.LabMarkers, nameof(snapshot.LabMarkers));
        var reports = Index(snapshot.LabReports, nameof(snapshot.LabReports));
        var journalRecords = Index(snapshot.JournalRecords, nameof(snapshot.JournalRecords));
        var symptomDefinitions = Index(snapshot.SymptomDefinitions, nameof(snapshot.SymptomDefinitions));
        var medicationLogs = Index(snapshot.MedicationLogs, nameof(snapshot.MedicationLogs));
        var labItems = new Dictionary<Guid, LabItem>();
        var planDoses = new Dictionary<Guid, (Guid ProfileId, PlanDose Dose)>();
        var stockEntries = new HashSet<Guid>();
        var pkParameterIds = new HashSet<Guid>();
        var pkObservationIds = new HashSet<Guid>();
        foreach (var medication in snapshot.Medications)
        {
            RequireProfile(profiles, medication.ProfileId, nameof(Medication));
            medication.CompoundInfo?.Validate();
        }

        foreach (var template in Index(snapshot.MedicationTemplates, nameof(snapshot.MedicationTemplates)).Values)
        {
            RequireProfile(profiles, template.ProfileId, nameof(MedicationTemplate));
            if (string.IsNullOrWhiteSpace(template.Name))
            {
                Reject("MedicationTemplates", "template name is required");
            }
            ValidateDefinition(template.Dose, template.ProfileId);
        }

        void ValidateDefinition(DoseDefinition definition, Guid profileId)
        {
            if (definition.MedicationId is { } id)
            {
                RequireMedication(medications, id, profileId);
            }
            definition.Validate();
        }

        foreach (var plan in snapshot.MedicationPlans)
        {
            RequireProfile(profiles, plan.ProfileId, nameof(MedicationPlan));
            if (string.IsNullOrWhiteSpace(plan.Name) || plan.StartsOn == default || plan.EndsOn < plan.StartsOn)
            {
                Reject("MedicationPlans", "invalid plan dates or name");
            }
            foreach (var dose in plan.Doses)
            {
                if (!planDoses.TryAdd(dose.Id, (plan.ProfileId, dose)))
                {
                    Reject("MedicationPlan.Doses", "duplicate PlanDose ID");
                }

                if (dose.PlanId != plan.Id)
                {
                    Reject("MedicationPlan.Doses", "PlanDose.PlanId does not match its containing plan");
                }

                ValidateDefinition(dose.Dose, plan.ProfileId);
                if (dose.Id == Guid.Empty || !dose.HasValidRecurrence())
                {
                    Reject("MedicationPlan.Doses", "invalid identity or recurrence");
                }
            }
        }

        foreach (var lot in snapshot.InventoryLots)
        {
            RequireProfile(profiles, lot.ProfileId, nameof(InventoryLot));
            RequireMedication(medications, lot.MedicationId, lot.ProfileId);
            foreach (var entry in lot.Entries)
            {
                if (!stockEntries.Add(entry.Id))
                {
                    Reject("InventoryLot.Entries", "duplicate StockEntry ID");
                }

                if (entry.Id == Guid.Empty)
                {
                    Reject("InventoryLot.Entries", "StockEntry ID cannot be empty");
                }
            }
        }

        foreach (var marker in snapshot.LabMarkers)
        {
            if (marker.IsBuiltIn && marker.ProfileId.HasValue || !marker.IsBuiltIn && !marker.ProfileId.HasValue)
            {
                Reject("LabMarkers", "built-in markers must be shared and custom markers must have a profile");
            }

            if (marker.ProfileId.HasValue)
            {
                RequireProfile(profiles, marker.ProfileId.Value, nameof(LabMarker));
            }
        }

        foreach (var report in snapshot.LabReports)
        {
            RequireProfile(profiles, report.ProfileId, nameof(LabReport));
            if (!report.HasValidSource())
            {
                Reject("LabReports", "invalid report source");
            }
            foreach (var item in report.Items)
            {
                if (!labItems.TryAdd(item.Id, item))
                {
                    Reject("LabReport.Items", "duplicate LabItem ID");
                }

                if (item.ReportId != report.Id)
                {
                    Reject("LabReport.Items", "LabItem.ReportId does not match its containing report");
                }

                if (!markers.TryGetValue(item.MarkerId, out var marker) ||
                    marker.ProfileId.HasValue && marker.ProfileId != report.ProfileId)
                {
                    Reject("LabReport.Items", "LabItem.MarkerId does not resolve within the report profile");
                }
            }
        }

        var removals = new HashSet<Guid>();
        var occurrences = new HashSet<(Guid, DateTimeOffset)>();
        foreach (var log in snapshot.MedicationLogs)
        {
            RequireProfile(profiles, log.ProfileId, nameof(MedicationLog));
            log.ValidateDetails();
            Medication? medication = null;
            if (log.MedicationId is Guid medicationId)
            {
                medication = RequireMedication(medications, medicationId, log.ProfileId);
            }

            if (log.InventoryLotId is Guid lotId)
            {
                if (log.Status != MedicationStatus.Completed || log.StartEventId != null ||
                    !lots.TryGetValue(lotId, out var lot) || lot.ProfileId != log.ProfileId || lot.MedicationId != log.MedicationId)
                {
                    Reject("MedicationLogs", "InventoryLotId does not match the medication log");
                }
            }

            if (log.PlanDoseId is Guid planDoseId)
            {
                if (!planDoses.TryGetValue(planDoseId, out var planDose) ||
                    planDose.ProfileId != log.ProfileId || planDose.Dose.Dose.MedicationId != log.MedicationId ||
                    !occurrences.Add((planDoseId, log.ScheduledAt!.Value)))
                {
                    Reject("MedicationLogs", "PlanDoseId does not match the medication log");
                }
            }

            if (log.StartEventId is Guid startEventId)
            {
                if (!medicationLogs.TryGetValue(startEventId, out var start) ||
                    start.ProfileId != log.ProfileId || start.MedicationId != log.MedicationId ||
                    start.Route != log.Route || !removals.Add(startEventId) || log.Date < start.Date ||
                    (log.Date == start.Date && log.Time < start.Time) ||
                    (start.EventType, log.EventType) is not
                        ((MedicationEventType.PatchApplied, MedicationEventType.PatchRemoved) or
                        (MedicationEventType.ImplantInserted, MedicationEventType.ImplantRemoved)))
                {
                    Reject("MedicationLogs", "StartEventId does not match the medication log");
                }
            }

            ValidateLogSnapshot(log, medication);
        }

        foreach (var record in snapshot.BodyMeasurementRecords)
        {
            RequireProfile(profiles, record.ProfileId, nameof(BodyMeasurementRecord));
            if (!record.HasValidMeasurements())
            {
                throw new InvalidDataException("Measurements require positive values and matching units.");
            }
        }

        foreach (var record in snapshot.GeneralMeasurementRecords)
        {
            RequireProfile(profiles, record.ProfileId, nameof(GeneralMeasurementRecord));
        }

        foreach (var record in snapshot.JournalRecords)
        {
            RequireProfile(profiles, record.ProfileId, nameof(JournalRecord));
        }

        foreach (var milestone in Index(snapshot.Milestones, nameof(snapshot.Milestones)).Values)
        {
            RequireProfile(profiles, milestone.ProfileId, nameof(Milestone));
            if (string.IsNullOrWhiteSpace(milestone.Name))
            {
                Reject(nameof(snapshot.Milestones), "milestone name is required");
            }
        }

        foreach (var record in snapshot.MedicalEvents)
        {
            RequireProfile(profiles, record.ProfileId, nameof(MedicalEvent));
        }

        foreach (var definition in snapshot.SymptomDefinitions)
        {
            RequireProfile(profiles, definition.ProfileId, nameof(SymptomDefinition));
        }

        foreach (var record in snapshot.SymptomRecords)
        {
            RequireProfile(profiles, record.ProfileId, nameof(SymptomRecord));
            if (!symptomDefinitions.TryGetValue(record.SymptomDefinitionId, out var definition) ||
                definition.ProfileId != record.ProfileId)
            {
                Reject("SymptomRecords", "SymptomDefinitionId does not match the symptom record profile");
            }

            if (record.JournalRecordId is Guid journalId &&
                (!journalRecords.TryGetValue(journalId, out var journal) || journal.ProfileId != record.ProfileId))
            {
                Reject("SymptomRecords", "JournalRecordId does not match the symptom record profile");
            }
        }

        foreach (var attachment in snapshot.Attachments)
        {
            ValidateAttachment(attachment, profiles, reports, medications, journalRecords, snapshot.MedicalEvents);
        }

        var models = Index(snapshot.PersonalPkModels, nameof(snapshot.PersonalPkModels));
        Index(snapshot.EstimationPreferences, nameof(snapshot.EstimationPreferences));
        Index(snapshot.PersonalPkModels.SelectMany(m => m.RouteAdjustments), "RouteAdjustments");
        var active = new HashSet<(Guid, string)>();
        bool ValidMarker(Guid? id, Guid owner) => id is null ||
            markers.TryGetValue(id.Value, out var marker) && (marker.ProfileId is null || marker.ProfileId == owner);

        foreach (var preference in snapshot.EstimationPreferences)
        {
            RequireProfile(profiles, preference.ProfileId, nameof(EstimationPreference));
            var selected = preference.PersonalPkModelId is { } id ? models.GetValueOrDefault(id) : null;
            if (!preference.HasValidSettings() || !preference.Matches(selected) ||
                !ValidMarker(preference.MarkerId, preference.ProfileId) ||
                (preference.ArchivedAt is null && !active.Add((preference.ProfileId, preference.TargetId))))
            {
                Reject("EstimationPreferences", "Invalid settings, selected revision or duplicate active preference");
            }
        }

        var series = new Dictionary<Guid, (Guid, string)>();
        var revisions = new HashSet<(Guid, int)>();
        foreach (var model in snapshot.PersonalPkModels)
        {
            RequireProfile(profiles, model.ProfileId, nameof(PersonalPkModel));
            var owner = (model.ProfileId, model.TargetId);
            if (!model.HasValidDefinition() || !ValidMarker(model.MarkerId, model.ProfileId) ||
                !revisions.Add((model.SeriesId, model.Revision)) ||
                (series.TryGetValue(model.SeriesId, out var existing) && existing != owner) ||
                model.Parameters.DistinctBy(p => p.Name).Count() != model.Parameters.Count ||
                model.Observations.DistinctBy(o => o.LabItemId).Count() != model.Observations.Count)
            {
                Reject("PersonalPkModels", "Invalid model, series, revision, marker or duplicate child");
            }
            series[model.SeriesId] = owner;
            var scopes = new HashSet<(string, RouteOfAdministration, Guid?)>();
            foreach (var adjustment in model.RouteAdjustments)
            {
                if (adjustment.ModelId != model.Id || !adjustment.HasValidSettings() ||
                    (adjustment.ArchivedAt is null && !scopes.Add((PkRouteAdjustment.NormalizeCode(adjustment.CompoundCode),
                        adjustment.Route, adjustment.MedicationId))))
                {
                    Reject("RouteAdjustments", "Invalid adjustment or duplicate active scope");
                }
                if (adjustment.MedicationId is { } medicationId)
                {
                    RequireMedication(medications, medicationId, model.ProfileId);
                }
            }

            if (model.Parameters.DistinctBy(p => p.Name).Count() != model.Parameters.Count)
            {
                Reject("PersonalPkModels.Parameters", "duplicate parameter name");
            }
            foreach (var parameter in model.Parameters)
            {
                if (!parameter.IsValid() || !pkParameterIds.Add(parameter.Id) || parameter.Id == Guid.Empty || parameter.ModelId != model.Id)
                {
                    Reject("PersonalPkModels.Parameters", "PkParameter IDs must be non-empty, unique, and match their containing model");
                }
            }

            foreach (var observation in model.Observations)
            {
                if (!pkObservationIds.Add(observation.Id) || observation.Id == Guid.Empty ||
                    observation.ModelId != model.Id || !labItems.TryGetValue(observation.LabItemId, out var item))
                {
                    Reject("PersonalPkModels.Observations", "PkObservation IDs must be non-empty, unique, and references must resolve");
                }

                var lab = labItems[observation.LabItemId];
                if (lab.MarkerId != model.MarkerId || reports[lab.ReportId].ProfileId != model.ProfileId)
                {
                    Reject("PersonalPkModels.Observations", "Lab result must match the model profile and marker");
                }
            }
        }
    }

    private static Dictionary<Guid, T> Index<T>(IEnumerable<T> values, string name) where T : TrackedRecord
    {
        var result = new Dictionary<Guid, T>();
        foreach (var value in values ?? throw new InvalidDataException($"{name} cannot be null."))
        {
            if (value is null || value.Id == Guid.Empty || !result.TryAdd(value.Id, value))
            {
                Reject(name, "record IDs must be non-empty and unique");
            }
        }

        return result;
    }

    private static void RequireProfile(IReadOnlyDictionary<Guid, Profile> profiles, Guid profileId, string recordType)
    {
        if (profileId == Guid.Empty || !profiles.ContainsKey(profileId))
        {
            Reject(recordType, "ProfileId does not resolve");
        }
    }

    private static Medication RequireMedication(IReadOnlyDictionary<Guid, Medication> medications, Guid medicationId, Guid profileId)
    {
        if (!medications.TryGetValue(medicationId, out var medication) || medication.ProfileId != profileId)
        {
            Reject("Medication reference", "MedicationId does not resolve within the profile");
        }

        return medication!;
    }

    private static void ValidateLogSnapshot(MedicationLog log, Medication? medication)
    {
        var isRemoval = log.EventType is MedicationEventType.PatchRemoved or MedicationEventType.ImplantRemoved;
        var requiresSnapshot = log.Status == MedicationStatus.Completed && !isRemoval;
        if (requiresSnapshot != (log.Snapshot is not null))
        {
            Reject("MedicationLogs", "snapshot presence does not match the medication event");
        }

        if (log.MedicationId is null)
        {
            if (log.InventoryLotId.HasValue || log.IsDoseUnknown ||
                (requiresSnapshot && log.Snapshot is not { MedicationId: null }))
            {
                Reject("MedicationLogs", "a direct administration has invalid references or status");
            }
        }
        else if (log.Snapshot is not null && log.Snapshot.MedicationId != medication!.Id)
        {
            Reject("MedicationLogs", "snapshot medication does not match the medication log");
        }

        if (log.Snapshot is { } snapshot)
        {
            if (snapshot.Quantity != log.Dose || snapshot.Unit != log.DoseUnit)
            {
                Reject("MedicationLogs", "snapshot quantity does not match the recorded dose");
            }
            snapshot.Validate();
        }
    }

    private static void ValidateAttachment(Attachment attachment, IReadOnlyDictionary<Guid, Profile> profiles,
        IReadOnlyDictionary<Guid, LabReport> reports, IReadOnlyDictionary<Guid, Medication> medications,
        IReadOnlyDictionary<Guid, JournalRecord> journals, IEnumerable<MedicalEvent> medicalEvents)
    {
        if (attachment.Content.Length == 0)
        {
            Reject("Attachments", "attachment content cannot be empty");
        }

        var parents = new[]
        {
            attachment.LabReportId.HasValue,
            attachment.MedicationId.HasValue,
            attachment.MedicalEventId.HasValue,
            attachment.JournalRecordId.HasValue,
        }.Count(value => value);
        if (parents != 1)
        {
            Reject("Attachments", "each attachment must have exactly one parent");
        }

        var profileId = attachment.LabReportId is Guid reportId && reports.TryGetValue(reportId, out var report)
            ? report.ProfileId
            : attachment.MedicationId is Guid medicationId && medications.TryGetValue(medicationId, out var medication)
                ? medication.ProfileId
                : attachment.JournalRecordId is Guid journalId && journals.TryGetValue(journalId, out var journal)
                    ? journal.ProfileId
                    : attachment.MedicalEventId is Guid eventId
                        ? medicalEvents.FirstOrDefault(value => value.Id == eventId)?.ProfileId ?? Guid.Empty
                        : Guid.Empty;
        RequireProfile(profiles, profileId, nameof(Attachment));
    }

    private static void Reject(string location, string reason) => throw new InvalidDataException($"Invalid data at {location}: {reason}.");
}
