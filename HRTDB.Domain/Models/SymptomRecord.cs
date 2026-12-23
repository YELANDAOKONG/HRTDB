namespace HRTDB.Domain.Models;

public sealed class SymptomDefinition : TrackedRecord
{
    public Guid ProfileId { get; init; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public sealed class SymptomRecord : TrackedRecord
{
    public Guid ProfileId { get; init; }
    public Guid SymptomDefinitionId { get; set; }
    public Guid? JournalRecordId { get; set; }
    public DateTimeOffset StartedAt
    {
        get;
        set => field = value.ToUniversalTime();
    }
    public DateTimeOffset? EndedAt
    {
        get;
        set => field = value?.ToUniversalTime();
    }
    /// <summary>Self-reported intensity from 0 to 10, or null when unscored.</summary>
    public int? Severity { get; set; }
    public string? Notes { get; set; }
}
