using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

public sealed class PlanDose : TrackedRecord
{
    public Guid PlanId { get; set; }
    // Non-null composite key keeps direct and product-based plan outcomes distinct in SQLite.
    private Guid MedicationKey { get; set; }
    public DoseDefinition Dose
    {
        get;
        set
        {
            field = value.Copy();
            MedicationKey = value.MedicationId.GetValueOrDefault();
        }
    } = new();
    public RecurrenceKind Recurrence { get; set; }
    public DateTimeOffset? AnchorAt
    {
        get;
        set => field = value?.ToUniversalTime();
    }
    public TimeSpan? Interval { get; set; }

    /// <summary>The daily UTC time; recurrence weekdays and boundaries also use UTC.</summary>
    public TimeOnly UtcTime { get; set; }
    public int IntervalDays { get; set; } = 1;
    public List<DayOfWeek> Weekdays { get; set; } = [];
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveThrough { get; set; }

    public bool HasValidRecurrence() => !(EffectiveThrough < EffectiveFrom) && Recurrence switch
    {
        RecurrenceKind.Calendar => AnchorAt is null && Interval is null && IntervalDays >= 1 &&
            Weekdays.All(Enum.IsDefined) && Weekdays.Distinct().Count() == Weekdays.Count,
        RecurrenceKind.FixedInterval => AnchorAt.HasValue && Interval >= TimeSpan.FromMinutes(1) &&
            Weekdays.Count == 0 && UtcTime == default && IntervalDays == 1,
        _ => false,
    };

    internal IEnumerable<DateTimeOffset> InstantsOn(DateOnly day, DateOnly planStart)
    {
        if (!HasValidRecurrence())
        {
            throw new InvalidOperationException("Invalid recurrence.");
        }
        if (day < EffectiveFrom || day > EffectiveThrough)
        {
            yield break;
        }
        if (Recurrence == RecurrenceKind.Calendar)
        {
            var anchor = EffectiveFrom ?? planStart;
            if (day >= anchor && (day.DayNumber - anchor.DayNumber) % IntervalDays == 0 &&
                (Weekdays.Count == 0 || Weekdays.Contains(day.DayOfWeek)))
            {
                yield return new DateTimeOffset(day, UtcTime, TimeSpan.Zero);
            }
            yield break;
        }

        var midnight = new DateTimeOffset(day, TimeOnly.MinValue, TimeSpan.Zero);
        var step = Interval!.Value.Ticks;
        var offset = (AnchorAt!.Value - midnight).Ticks;
        if (offset < 0)
        {
            offset = (step - (-offset % step)) % step;
        }
        while (offset < TimeSpan.TicksPerDay)
        {
            yield return midnight.AddTicks(offset);
            if (step >= TimeSpan.TicksPerDay - offset)
            {
                yield break;
            }
            offset += step;
        }
    }

    internal bool IsDue(DateOnly day, DateOnly planStart) => InstantsOn(day, planStart).Any();
}
