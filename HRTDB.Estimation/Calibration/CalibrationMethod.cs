namespace HRTDB.Estimation.Calibration;

public enum CalibrationMethod
{
    None,
    Amplitude,
    AmplitudeAndAbsorption,
    Mipd,
    HybridMipd,
    Ekf,
    OuKalman,
    FullBayes,
    Mcmc,
    Profile
}
