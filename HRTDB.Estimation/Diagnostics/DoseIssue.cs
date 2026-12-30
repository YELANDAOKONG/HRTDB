namespace HRTDB.Estimation.Diagnostics;

public enum DoseIssue
{
    NotAvailableAtCutoff,
    VersionUnverifiable,
    UnknownOrEstimatedTime,
    MissingDoseSnapshot,
    UnidentifiedIngredient,
    UnsupportedPreparationOrRoute,
    UnknownOrEstimatedMass,
    MissingSublingualDuration,
    MissingReleaseRate,
    MissingOrInvalidWearInterval,
    UnmatchedRemoval,
    PlannedWearUsed,
    UnsupportedGelApplication,
    DefaultGelAreaUsed,
    ExperimentalDepotPrior,
    UncertainSublingualExposure,
    UncertainLayeredGelExposure,
    UnrecognizedPreparationForm,
    UnrecognizedVehicle,
    UnrecognizedApplicationSite,
    UnmodeledTopicalProduct,
    AssumedOilVehicle,
    PatchLoadUsed,
    PatchWearOpen
}
