namespace HRTDB.Estimation;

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
    UnsupportedSpecimen
}
