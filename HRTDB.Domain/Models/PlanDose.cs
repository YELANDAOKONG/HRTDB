using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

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
        if (IntervalDays < 1)
        {
            throw new InvalidOperationException("The dose recurrence interval must be at least one day.");
        }

        var anchor = EffectiveFrom ?? planStart;
        return day >= anchor && !(day > EffectiveThrough)
            && (day.DayNumber - anchor.DayNumber) % IntervalDays == 0
            && (Weekdays.Count == 0 || Weekdays.Contains(day.DayOfWeek));
    }
}
