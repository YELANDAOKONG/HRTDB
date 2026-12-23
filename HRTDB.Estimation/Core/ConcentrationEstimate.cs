namespace HRTDB.Estimation.Core;

/// <summary>A partial exogenous value includes modeled doses only; no total is given for incomplete history.</summary>
public sealed record ConcentrationEstimate(DateTimeOffset At, double Exogenous, double? Total,
    bool HasIncompleteHistory, bool UsesPlannedWear);
