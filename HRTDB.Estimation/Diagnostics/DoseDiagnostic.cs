namespace HRTDB.Estimation.Diagnostics;

public sealed record DoseDiagnostic(Guid LogId, DoseIssue Issue, string? CompoundCode = null);
