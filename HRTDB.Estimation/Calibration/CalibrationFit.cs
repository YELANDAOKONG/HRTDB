namespace HRTDB.Estimation.Calibration;

internal readonly record struct CalibrationFit(CalibrationStatus Status, double Amplitude = 1,
    double DepotAbsorption = 1, bool AmplitudeAtBound = false, int IndependentSampleClusters = 0,
    AbsorptionDiagnostic AbsorptionEvidence = AbsorptionDiagnostic.NotRequested);
