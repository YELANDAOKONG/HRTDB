namespace HRTDB.Domain.Models;

public sealed record PatchDetails(decimal? ReleaseMcgPerDay = null, decimal? PlannedWearHours = null);
