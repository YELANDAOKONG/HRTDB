namespace HRTDB.Domain.Models;

public sealed class SymptomDefinition : TrackedRecord
{
    public Guid ProfileId { get; init; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}