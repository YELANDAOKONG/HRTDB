namespace HRTDB.Estimation.Calibration;

public enum CalibrationStatus
{
    NotRequested,
    NoInformativeSamples,
    AmplitudeFitted,
    AbsorptionNotIdentifiable,
    AmplitudeAndAbsorptionFitted,
    Personalized,
    Degraded
}
