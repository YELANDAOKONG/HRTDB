namespace HRTDB.Estimation.Parameters;

/// <summary>Identifies an immutable HRTDB release of population priors; the source is not a clinical validation.</summary>
public sealed record ParameterSetInfo(string Id, string Version, string Name, string Source, string Applicability);
