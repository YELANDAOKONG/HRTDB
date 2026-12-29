using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Domain.Tests.Models;

public sealed class MedicationPlanTests
{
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
    public void OccurrencesOn_ActiveDoses_SortsByUtcTimeAndOmitsArchivedDoses()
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
    [InlineData(0)]
    [InlineData(-1)]
    public void OccurrencesOn_NonPositiveInterval_RejectsInvalidRecurrenceBeforeSaving(int intervalDays)
    {
        var dose = DoseAt(8);
        dose.IntervalDays = intervalDays;
        var plan = new MedicationPlan { StartsOn = _startsOn, Doses = [dose] };

        Assert.Throws<InvalidOperationException>(() => plan.OccurrencesOn(_startsOn).ToArray());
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
    public void OccurrencesOn_AroundMidnight_UsesTheRequestedUtcCalendarDay()
    {
        var dose = DoseAt(23);
        dose.UtcTime = TimeOnly.MaxValue;
        var midnight = DoseAt(0);
        midnight.Weekdays = [DayOfWeek.Tuesday];
        var plan = new MedicationPlan { StartsOn = _startsOn, Doses = [dose, midnight] };

        var monday = Assert.Single(plan.OccurrencesOn(_startsOn));
        var tuesday = plan.OccurrencesOn(_startsOn.AddDays(1)).First();

        Assert.True(monday.ScheduledAt.EqualsExact(new DateTimeOffset(_startsOn, TimeOnly.MaxValue, TimeSpan.Zero)));
        Assert.True(tuesday.ScheduledAt.EqualsExact(UtcAt(_startsOn.AddDays(1), 0)));
    }

    [Theory]
    [InlineData(3, 9, 2, 30)]
    [InlineData(11, 2, 1, 0)]
    public void OccurrencesOn_LocalClockTransitionDates_DoesNotShiftUtcTime(
        int month, int dayOfMonth, int hour, int minute)
    {
        var day = new DateOnly(2025, month, dayOfMonth);
        var dose = DoseAt(hour);
        dose.UtcTime = new TimeOnly(hour, minute);
        var plan = new MedicationPlan { StartsOn = day, Doses = [dose] };

        var scheduled = Assert.Single(plan.OccurrencesOn(day));

        Assert.True(scheduled.ScheduledAt.EqualsExact(new DateTimeOffset(day, dose.UtcTime, TimeSpan.Zero)));
    }

    [Fact]
    public void FixedIntervals_PreserveAnchorAndRejectMixedOrUnboundedRules()
    {
        var dose = DoseAt(0);
        dose.Recurrence = RecurrenceKind.FixedInterval;
        dose.AnchorAt = UtcAt(_startsOn, 8).ToOffset(TimeSpan.FromHours(8));
        dose.Interval = TimeSpan.FromHours(84);
        var plan = new MedicationPlan { StartsOn = _startsOn, Doses = [dose] };
        Assert.Equal(UtcAt(_startsOn, 8), Assert.Single(plan.OccurrencesOn(_startsOn)).ScheduledAt);
        Assert.Empty(plan.OccurrencesOn(_startsOn.AddDays(2)));
        Assert.Equal(UtcAt(_startsOn.AddDays(3), 20), Assert.Single(plan.OccurrencesOn(_startsOn.AddDays(3))).ScheduledAt);
        dose.Interval = TimeSpan.FromHours(8);
        Assert.Equal(2, plan.OccurrencesOn(_startsOn).Count());
        Assert.Equal(3, plan.OccurrencesOn(_startsOn.AddDays(1)).Count());
        dose.Weekdays.Add(DayOfWeek.Monday);
        Assert.False(dose.HasValidRecurrence());
        dose.Weekdays.Clear();
        dose.Interval = TimeSpan.FromSeconds(59);
        Assert.Throws<InvalidOperationException>(() => plan.OccurrencesOn(_startsOn).ToArray());
    }

    [Fact]
    public void DoseSources_RejectMixedOrIncompleteDefinitions()
    {
        var direct = new DoseDefinition { DirectIngredients = [new("Sample", null, 1)] };
        Assert.Throws<ArgumentException>(() => (direct with { MedicationId = Guid.NewGuid() }).Validate());
        Assert.Throws<ArgumentException>(() => (direct with { Quantity = 1 }).Validate());
        Assert.Throws<ArgumentException>(() => (direct with { Route = RouteOfAdministration.Implant }).Validate());
        Assert.Throws<ArgumentException>(() => (direct with { Administration = new() { Gel = new(100) } }).Validate());
        Assert.Throws<ArgumentException>(() => new BodyRegion(" "));
    }

    private static PlanDose DoseAt(int hour) => new()
    {
        UtcTime = new TimeOnly(hour, 0),
        Dose = new() { MedicationId = Guid.NewGuid(), Route = RouteOfAdministration.Oral, Quantity = 2.5m, Unit = MedicationDoseUnit.Tablet },
    };

    private static DateTimeOffset UtcAt(DateOnly day, int hour) => new(day, new TimeOnly(hour, 0), TimeSpan.Zero);

    private static ScheduledDose ExpectedDose(PlanDose dose, DateTimeOffset instant) =>
        new(dose.Id, instant, dose.Dose);
}
