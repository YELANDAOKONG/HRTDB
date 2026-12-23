namespace HRTDB.Estimation.Parameters;

/// <summary>Effective rates for the recorded area, site and dose, in inverse hours.</summary>
public sealed record AppliedGelParameters(LayeredGelParameters Prior, double AreaCm2, double PenetrationRate,
    double SurfaceLossRate, double ReservoirReleaseRate, double? WashAfterHours);
