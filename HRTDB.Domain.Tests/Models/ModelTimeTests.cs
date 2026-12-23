using System.Globalization;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Domain.Tests.Models;

public sealed class ModelTimeTests
{
    [Fact]
    public void DeserializeObject_OffsetCrossesMidnight_NormalizesWithoutShiftingTheInstant()
    {
        const string json = """
            {"Date":"2026-12-23","CreatedAt":"2026-12-24T01:30:00.0000001+08:00","DeferredUntil":"2026-12-23T23:55:00-05:00"}
            """;
        var log = Assert.IsType<MedicationLog>(JsonConvert.DeserializeObject<MedicationLog>(json, HrtDbJsonSettings.Default));

        Assert.True(log.CreatedAt.EqualsExact(new DateTimeOffset(2026, 12, 23, 17, 30, 0, TimeSpan.Zero).AddTicks(1)));
        Assert.True(log.DeferredUntil!.Value.EqualsExact(new DateTimeOffset(2026, 12, 24, 4, 55, 0, TimeSpan.Zero)));
        Assert.Null(log.ScheduledAt);
        Assert.Null(log.Time);
        var serialized = JsonConvert.SerializeObject(log, HrtDbJsonSettings.Default);
        Assert.Contains("2026-12-23T17:30:00.0000001+00:00", serialized);
        Assert.DoesNotContain("TimeZoneId", serialized);
    }

    [Fact]
    public void DeserializeBson_OffsetBearingInstantAndDateOnly_RoundTripSeparately()
    {
        var utc = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero).AddMilliseconds(125);
        var log = new MedicationLog { Date = new DateOnly(2026, 12, 23), CreatedAt = utc.ToOffset(TimeSpan.FromHours(-5)) };

        var result = Assert.IsType<MedicationLog>(HrtDbJsonSettings.DeserializeBson<MedicationLog>(HrtDbJsonSettings.SerializeBson(log)));

        Assert.True(result.CreatedAt.EqualsExact(utc));
        Assert.Equal(log.Date, result.Date);
        Assert.Null(result.Time);
    }

    [Fact]
    public void SerializeObject_LocalCalendarAndClockFormats_DoNotChangeDatesOrTimes()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            var culture = (CultureInfo)CultureInfo.GetCultureInfo("th-TH").Clone();
            culture.DateTimeFormat.TimeSeparator = ".";
            CultureInfo.CurrentCulture = culture;
            var report = new LabReport
            {
                CollectionDate = new DateOnly(2026, 12, 24), ReportDate = new DateOnly(2026, 12, 25),
                CollectionTime = new TimeOnly(8, 30),
            };

            var json = JObject.Parse(JsonConvert.SerializeObject(report, HrtDbJsonSettings.Default));

            Assert.Equal("2026-12-24", (string?)json[nameof(LabReport.CollectionDate)]);
            Assert.Equal("2026-12-25", (string?)json[nameof(LabReport.ReportDate)]);
            Assert.Equal("08:30:00.0000000", (string?)json[nameof(LabReport.CollectionTime)]);
            Assert.Null(json[nameof(LabReport.ReportTime)]);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public void ValueRecords_OffsetInputsInConstructorsAndCopies_AreUtc()
    {
        var utc = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);
        var offset = utc.ToOffset(TimeSpan.FromHours(-5));
        var dose = new ScheduledDose(Guid.NewGuid(), Guid.NewGuid(), offset, RouteOfAdministration.Oral, 1m, MedicationDoseUnit.Mg);
        var stock = new StockEntry(Guid.NewGuid(), offset, StockAction.Receipt, 1m);

        Assert.True(dose.ScheduledAt.EqualsExact(utc));
        Assert.True((dose with { ScheduledAt = offset }).ScheduledAt.EqualsExact(utc));
        Assert.True(stock.RecordedAt.EqualsExact(utc));
        Assert.True((stock with { RecordedAt = offset }).RecordedAt.EqualsExact(utc));
    }
}
