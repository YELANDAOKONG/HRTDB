using HRTDB.Domain.Enums;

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

public sealed class PlanDose : TrackedRecord
{
    public Guid PlanId { get; set; }
    public Guid MedicationId { get; set; }
    public RouteOfAdministration Route { get; set; }
    public decimal Quantity { get; set; }
    public MedicationDoseUnit Unit { get; set; }
    /// <summary>The daily UTC time; recurrence weekdays and boundaries also use UTC.</summary>
    public TimeOnly UtcTime { get; set; }
    public int IntervalDays { get; set; } = 1;
    public List<DayOfWeek> Weekdays { get; set; } = [];
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveThrough { get; set; }

    internal bool IsDue(DateOnly day, DateOnly planStart)
    {
        var anchor = EffectiveFrom ?? planStart;
        return day >= anchor && !(day > EffectiveThrough)
            && (day.DayNumber - anchor.DayNumber) % IntervalDays == 0
            && (Weekdays.Count == 0 || Weekdays.Contains(day.DayOfWeek));
    }
}
