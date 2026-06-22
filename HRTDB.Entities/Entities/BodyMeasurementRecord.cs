using HRTDB.Domain.Enums;

namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.BodyMeasurementRecord"/>.</summary>
public class BodyMeasurementRecord
{
    public Guid Id { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly? Time { get; set; }

    public decimal? Height { get; set; }
    public LengthUnit? HeightUnit { get; set; }

    public decimal? Weight { get; set; }
    public MassUnit? WeightUnit { get; set; }

    public string? Notes { get; set; }
}
