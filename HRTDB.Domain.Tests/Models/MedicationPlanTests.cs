using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Domain.Tests.Models;

public sealed class MedicationPlanTests
{
    private const string NewYorkTimeZone = "America/New_York";
    private static readonly DateOnly _startsOn = new(2025, 1, 6);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void OccurrencesOn_PlanDateWindow_IncludesBothStartAndEnd(int daysAfterStart, bool isDue)
    {
        var plan = new MedicationPlan { StartsOn = _startsOn, EndsOn = _startsOn.AddDays(1), Doses = [DoseAt(8)] };

        var occurrences = plan.OccurrencesOn(_startsOn.AddDays(daysAfterStart));

        if (isDue)
        {
            Assert.Single(occurrences);
        }
        else
        {
            Assert.Empty(occurrences);
        }
    }

    [Fact]
    public void OccurrencesOn_ActiveDoses_SortsByLocalTimeAndOmitsArchivedDoses()
    {
        var morning = DoseAt(8);
        var evening = DoseAt(20);
        var archived = DoseAt(12);
        archived.ArchivedAt = UtcAt(_startsOn, 0);
        var plan = new MedicationPlan { StartsOn = _startsOn, Doses = [evening, archived, morning] };
        var day = _startsOn.AddDays(30);

        var occurrences = plan.OccurrencesOn(day);

        Assert.Collection(occurrences,
            item => Assert.Equal(ExpectedDose(morning, UtcAt(day, 8)), item),
            item => Assert.Equal(ExpectedDose(evening, UtcAt(day, 20)), item));
    }

    [Fact]
    public void OccurrencesOn_ArchivedPlan_YieldsNothingEvenWhenDoseIsDue()
    {
        var plan = new MedicationPlan { StartsOn = _startsOn, ArchivedAt = UtcAt(_startsOn, 0), Doses = [DoseAt(8)] };

        Assert.Empty(plan.OccurrencesOn(_startsOn));
    }

    [Theory]
    [InlineData(2, true, false)]
    [InlineData(3, false, false)]
    [InlineData(4, true, true)]
    [InlineData(5, false, false)]
    [InlineData(6, true, false)]
    [InlineData(7, false, true)]
    [InlineData(8, true, false)]
    [InlineData(10, true, false)]
    public void OccurrencesOn_RecurringDoses_RespectsAnchorIntervalWeekdaysAndEffectiveWindow(
        int daysAfterStart, bool everyOtherDayDue, bool restrictedDoseDue)
    {
        var everyOtherDay = DoseAt(8);
        everyOtherDay.IntervalDays = 2;
        var restricted = DoseAt(18);
        restricted.IntervalDays = 3;
        restricted.EffectiveFrom = _startsOn.AddDays(4); // Friday, January 10.
        restricted.EffectiveThrough = _startsOn.AddDays(7); // Monday, January 13.
        restricted.Weekdays = [DayOfWeek.Friday, DayOfWeek.Monday];
        var plan = new MedicationPlan { StartsOn = _startsOn, Doses = [everyOtherDay, restricted] };
        var day = _startsOn.AddDays(daysAfterStart);

        var ids = plan.OccurrencesOn(day).Select(item => item.PlanDoseId).ToArray();

        Assert.Equal(everyOtherDayDue, ids.Contains(everyOtherDay.Id));
        Assert.Equal(restrictedDoseDue, ids.Contains(restricted.Id));
    }

    [Theory]
    [InlineData(2, false)] // Before the dose starts.
    [InlineData(4, true)]  // Friday, the anchor.
    [InlineData(6, false)] // Sunday matches the interval but not the weekdays.
    [InlineData(7, false)] // Monday matches the weekdays but not the interval.
    [InlineData(8, true)]  // Tuesday matches both and is the last effective day.
    [InlineData(10, false)] // Thursday matches both but falls after the effective window.
    public void IsDue_DoseRules_RequiresEveryRecurrenceCondition(int daysAfterStart, bool expected)
    {
        var dose = DoseAt(8);
        dose.IntervalDays = 2;
        dose.EffectiveFrom = _startsOn.AddDays(4);
        dose.EffectiveThrough = _startsOn.AddDays(8);
        dose.Weekdays = [DayOfWeek.Friday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday];

        Assert.Equal(expected, dose.IsDue(_startsOn.AddDays(daysAfterStart), _startsOn));
    }

    [Fact]
    public void OccurrencesOn_EveningInNegativeOffsetZone_UsesNextUtcCalendarDay()
    {
        var plan = new MedicationPlan { StartsOn = _startsOn, TimeZoneId = NewYorkTimeZone, Doses = [DoseAt(23)] };

        var scheduled = Assert.Single(plan.OccurrencesOn(_startsOn));

        Assert.Equal(UtcAt(_startsOn.AddDays(1), 4), scheduled.ScheduledAt);
        Assert.Equal(TimeSpan.Zero, scheduled.ScheduledAt.Offset);
    }

    [Theory]
    [InlineData(3, 9, 2, 30, 7)] // Spring gap: 02:30 becomes 03:00 EDT.
    [InlineData(11, 2, 1, 0, 6)] // Autumn overlap: 01:00 uses EST.
    public void OccurrencesOn_ClockTransition_UsesFirstValidMinuteOrStandardOffset(
        int month, int dayOfMonth, int localHour, int localMinute, int expectedUtcHour)
    {
        var day = new DateOnly(2025, month, dayOfMonth);
        var dose = DoseAt(localHour);
        dose.LocalTime = new TimeOnly(localHour, localMinute);
        var plan = new MedicationPlan { StartsOn = day, TimeZoneId = NewYorkTimeZone, Doses = [dose] };

        var scheduled = Assert.Single(plan.OccurrencesOn(day));

        Assert.Equal(UtcAt(day, expectedUtcHour), scheduled.ScheduledAt);
        Assert.Equal(TimeSpan.Zero, scheduled.ScheduledAt.Offset);
    }

    private static PlanDose DoseAt(int hour) => new()
    {
        MedicationId = Guid.NewGuid(),
        LocalTime = new TimeOnly(hour, 0),
        Route = RouteOfAdministration.Oral,
        Quantity = 2.5m,
        Unit = MedicationDoseUnit.Tablet,
    };

    private static DateTimeOffset UtcAt(DateOnly day, int hour) => new(day, new TimeOnly(hour, 0), TimeSpan.Zero);

    private static ScheduledDose ExpectedDose(PlanDose dose, DateTimeOffset instant) =>
        new(dose.Id, dose.MedicationId, instant, dose.Route, dose.Quantity, dose.Unit);
}
