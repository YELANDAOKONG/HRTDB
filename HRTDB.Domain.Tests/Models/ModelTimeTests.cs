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
        var log = Assert.IsType<MedicationLog>(JsonConvert.DeserializeObject<MedicationLog>(json, HrtDbSerializationSettings.Default));

        Assert.True(log.CreatedAt.EqualsExact(new DateTimeOffset(2026, 12, 23, 17, 30, 0, TimeSpan.Zero).AddTicks(1)));
        Assert.True(log.DeferredUntil!.Value.EqualsExact(new DateTimeOffset(2026, 12, 24, 4, 55, 0, TimeSpan.Zero)));
        Assert.Null(log.ScheduledAt);
        Assert.Null(log.Time);
        var serialized = JsonConvert.SerializeObject(log, HrtDbSerializationSettings.Default);
        Assert.Contains("2026-12-23T17:30:00.0000001+00:00", serialized);
        Assert.DoesNotContain("TimeZoneId", serialized);
    }

    [Fact]
    public void DeserializeBson_OffsetBearingInstantAndDateOnly_RoundTripSeparately()
    {
        var instant = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero).AddTicks(1);
        var id = Guid.Parse("d94174fb-6ea4-4eb1-9b7f-f0fa669802d3");
        var log = new MedicationLog
        {
            Id = id,
            Date = new DateOnly(2026, 12, 23),
            CreatedAt = instant.ToOffset(TimeSpan.FromHours(-5)),
            DeferredUntil = instant,
            Dose = 0.1234567890123456789012345678m,
            Time = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1)),
        };

        var bson = HrtDbSerializationSettings.SerializeBson(log);
        var result = Assert.IsType<MedicationLog>(HrtDbSerializationSettings.DeserializeBson<MedicationLog>(bson));

        Assert.Equal(id, result.Id);
        Assert.True(result.CreatedAt.EqualsExact(instant));
        Assert.Equal(log.Date, result.Date);
        Assert.Equal(log.Time, result.Time);
        Assert.Equal(log.DeferredUntil, result.DeferredUntil);
        Assert.Equal(log.Dose, result.Dose);
    }

    [Fact]
    public void DeserializeBson_TrailingBytes_AreRejected()
    {
        var bson = HrtDbSerializationSettings.SerializeBson(new GeneralVersion());
        byte[] invalidBson = [.. bson, 0];

        Assert.Throws<JsonSerializationException>(() =>
        {
            HrtDbSerializationSettings.DeserializeBson<GeneralVersion>(invalidBson);
        });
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

            var json = JObject.Parse(JsonConvert.SerializeObject(report, HrtDbSerializationSettings.Default));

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
        var dose = new ScheduledDose(Guid.NewGuid(), offset, new() { MedicationId = Guid.NewGuid(), Quantity = 1m, Unit = MedicationDoseUnit.Mg });
        var stock = new StockEntry(Guid.NewGuid(), offset, StockAction.Receipt, 1m);

        Assert.True(dose.ScheduledAt.EqualsExact(utc));
        Assert.True((dose with { ScheduledAt = offset }).ScheduledAt.EqualsExact(utc));
        Assert.True(stock.RecordedAt.EqualsExact(utc));
        Assert.True((stock with { RecordedAt = offset }).RecordedAt.EqualsExact(utc));
    }
}
