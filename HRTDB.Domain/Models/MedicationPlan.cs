using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

public sealed class MedicationPlan : TrackedRecord
{
    public string Name { get; set; } = string.Empty;
    public DateOnly StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public string TimeZoneId { get; set; } = "UTC";
    public List<PlanDose> Doses { get; set; } = [];

    /// <summary>Expand one local calendar day. End dates are inclusive.
    /// A skipped clock time moves to the next valid minute. An overlap uses the standard offset.</summary>
    public IEnumerable<ScheduledDose> OccurrencesOn(DateOnly day)
    {
        if (ArchivedAt.HasValue || day < StartsOn || day > EndsOn) yield break;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        foreach (var dose in Doses.OrderBy(d => d.LocalTime))
        {
            if (dose.ArchivedAt.HasValue || !dose.IsDue(day, StartsOn)) continue;
            var local = day.ToDateTime(dose.LocalTime);
            while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
            var instant = TimeZoneInfo.ConvertTimeToUtc(local, zone);
            yield return new ScheduledDose(dose.Id, dose.MedicationId, instant, dose.Route, dose.Quantity, dose.Unit);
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
    public TimeOnly LocalTime { get; set; }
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

public sealed record ScheduledDose(Guid PlanDoseId, Guid MedicationId, DateTimeOffset ScheduledAt,
    RouteOfAdministration Route, decimal Quantity, MedicationDoseUnit Unit);
