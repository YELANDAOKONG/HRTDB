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

        foreach (var dose in Doses.OrderBy(d => d.UtcTime))
        {
            if (dose.ArchivedAt.HasValue || !dose.IsDue(day, StartsOn))
            {
                continue;
            }

            var instant = new DateTimeOffset(day, dose.UtcTime, TimeSpan.Zero);
            yield return new ScheduledDose(dose.Id, dose.MedicationId, instant, dose.Route, dose.Quantity, dose.Unit)
            {
                ProfileId = ProfileId,
            };
        }
    }
}
