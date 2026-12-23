namespace HRTDB.Domain.Models;

public enum MedicalEventType
{
    Other, Surgery, Gonadectomy, TherapyStarted, TherapyPaused, TherapyResumed, RegimenChanged, TherapyStopped
}

public sealed class MedicalEvent : TrackedRecord
{
    public Guid ProfileId { get; init; }
    public MedicalEventType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Facility { get; set; }
    public string? Notes { get; set; }
}
