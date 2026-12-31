namespace HRTDB.Estimation.Diagnostics;

public enum LabDisposition
{
    Used,
    NotRequested,
    NotAvailableAtCutoff,
    VersionUnverifiable,
    UnknownCollectionTime,
    UnknownOrInvalidReportTime,
    ExcludedByReview,
    NonQuantitativeResult,
    UnsupportedUnit,
    AtOrBelowBaseline,
    IncompleteDoseHistory,
    InsufficientDrugContribution,
    MismatchedReport,
    MixedRouteExposure,
    UnsupportedSpecimen
}
