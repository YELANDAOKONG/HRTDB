namespace HRTDB.Estimation.Parameters;

/// <summary>Product-specific surface and skin reservoir priors. Rates are per hour.</summary>
public sealed record LayeredGelParameters(string BrandName, decimal StrengthMgPerGram, double ReferenceAreaCm2,
    double ReferenceDoseMg, double PenetrationRate, double SurfaceLossRate, double ReservoirReleaseRate, string Source);
