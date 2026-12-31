using HRTDB.Domain.Enums;

namespace HRTDB.Estimation.Calibration;

public sealed record ParameterEstimate(RouteOfAdministration? Route, string Parameter, double Multiplier,
    double? Lower = null, double? Upper = null);
