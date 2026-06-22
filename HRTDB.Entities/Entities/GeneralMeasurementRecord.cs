using HRTDB.Domain.Enums;

namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.GeneralMeasurementRecord"/>.</summary>
public class GeneralMeasurementRecord
{
    public Guid Id { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly? Time { get; set; }
    public GeneralMeasurementType Type { get; set; }
    public decimal Value { get; set; }
    public GeneralMeasurementUnit Unit { get; set; }
    public string? Notes { get; set; }
}
