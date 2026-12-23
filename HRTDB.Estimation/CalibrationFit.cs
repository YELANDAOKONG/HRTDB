namespace HRTDB.Estimation;

internal readonly record struct CalibrationFit(CalibrationStatus Status, double Amplitude = 1,
    double DepotAbsorption = 1, bool AmplitudeAtBound = false);
