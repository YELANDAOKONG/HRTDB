namespace HRTDB.Domain.Models;

public sealed class MedicationPlan : TrackedRecord
{
    public Guid ProfileId { get; init; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public List<PlanDose> Doses { get; set; } = [];

    /// <summary>Expand one UTC calendar day. Effective and plan end dates are inclusive.</summary>
    public IEnumerable<ScheduledDose> OccurrencesOn(DateOnly day)
    {
        if (ArchivedAt.HasValue || day < StartsOn || day > EndsOn)
        {
            yield break;
        }

        var occurrences = Doses.Where(d => d.ArchivedAt is null)
            .SelectMany(d => d.InstantsOn(day, StartsOn)
                .Select(at => new ScheduledDose(d.Id, at, d.Dose) { ProfileId = ProfileId }));
        foreach (var occurrence in occurrences.OrderBy(o => o.ScheduledAt).ThenBy(o => o.PlanDoseId))
        {
            yield return occurrence;
        }
    }
}
