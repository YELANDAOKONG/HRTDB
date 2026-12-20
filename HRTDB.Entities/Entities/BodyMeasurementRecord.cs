using HRTDB.Domain.Enums;

namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.BodyMeasurementRecord"/>.</summary>
public class BodyMeasurementRecord : HRTDB.Domain.Models.TrackedRecord
{
    public DateOnly Date { get; set; }
    public TimeOnly? Time { get; set; }

    public decimal? Height { get; set; }
    public LengthUnit? HeightUnit { get; set; }

    public decimal? Weight { get; set; }
    public MassUnit? WeightUnit { get; set; }

    public decimal? Bust { get; set; }
    public decimal? Underbust { get; set; }
    public decimal? Waist { get; set; }
    public decimal? Hips { get; set; }
    public LengthUnit? CircumferenceUnit { get; set; }

    public string? Notes { get; set; }
}
