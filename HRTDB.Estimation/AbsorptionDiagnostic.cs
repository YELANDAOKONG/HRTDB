namespace HRTDB.Estimation;

public enum AbsorptionDiagnostic
{
    NotRequested,
    NoInformativeSamples,
    TooFewIndependentSamples,
    NoDepotContribution,
    SearchBoundReached,
    BroadSupport,
    MultipleSupportedRegions,
    AmplitudeAtBound,
    Identified
}
