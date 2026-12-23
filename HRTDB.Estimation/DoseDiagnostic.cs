namespace HRTDB.Estimation;

public sealed record DoseDiagnostic(Guid LogId, DoseIssue Issue, string? CompoundCode = null);
