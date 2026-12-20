namespace HRTDB.Domain.Models;

/// <summary>Binary content with exactly one owning record.</summary>
public sealed class Attachment : TrackedRecord
{
    public Guid? LabReportId { get; set; }
    public Guid? MedicationId { get; set; }
    public Guid? MedicalEventId { get; set; }
    public Guid? JournalRecordId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public byte[] Content { get; set; } = [];
}
