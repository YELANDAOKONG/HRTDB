using HRTDB.Domain.Models;

namespace HRTDB.Data.Models;

public sealed class DataSnapshot
{
    public GeneralVersion GeneralVersion { get; init; } = new();
    public List<Profile> Profiles { get; init; } = [];
    public List<Medication> Medications { get; init; } = [];
    public List<MedicationLog> MedicationLogs { get; init; } = [];
    public List<MedicationTemplate> MedicationTemplates { get; init; } = [];
    public List<MedicationPlan> MedicationPlans { get; init; } = [];
    public List<InventoryLot> InventoryLots { get; init; } = [];
    public List<LabMarker> LabMarkers { get; init; } = [];
    public List<LabReport> LabReports { get; init; } = [];
    public List<BodyMeasurementRecord> BodyMeasurementRecords { get; init; } = [];
    public List<GeneralMeasurementRecord> GeneralMeasurementRecords { get; init; } = [];
    public List<JournalRecord> JournalRecords { get; init; } = [];
    public List<Milestone> Milestones { get; init; } = [];
    public List<MedicalEvent> MedicalEvents { get; init; } = [];
    public List<SymptomDefinition> SymptomDefinitions { get; init; } = [];
    public List<SymptomRecord> SymptomRecords { get; init; } = [];
    public List<Attachment> Attachments { get; init; } = [];
    public List<EstimationPreference> EstimationPreferences { get; init; } = [];
    public List<PersonalPkModel> PersonalPkModels { get; init; } = [];
}
