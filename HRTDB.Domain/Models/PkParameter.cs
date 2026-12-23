namespace HRTDB.Domain.Models;

public sealed class PkParameter : TrackedRecord
{
    public Guid ModelId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public string Unit { get; set; } = string.Empty;
}
