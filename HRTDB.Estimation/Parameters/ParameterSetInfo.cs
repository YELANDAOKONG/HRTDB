namespace HRTDB.Estimation.Parameters;

/// <summary>Identifies a set of population priors; the source is not a clinical validation.</summary>
public sealed record ParameterSetInfo(string Id, string Name, string Source, string Applicability);
