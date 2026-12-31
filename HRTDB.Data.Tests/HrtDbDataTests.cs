using System.Security.Cryptography;
using System.Text;

using Newtonsoft.Json.Linq;

using HRTDB.Data;
using HRTDB.Data.Enums;
using HRTDB.Data.Models;
using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Data.Tests;

public sealed class HrtDbDataTests
{
    [Fact]
    public void Import_RequiresSupportedEnvelopeVersion()
    {
        var credentials = DataEncryptionCredentials.FromKey(RandomNumberGenerator.GetBytes(32));
        var data = HrtDbData.Export(new DataSnapshot(), DataFormat.Json, credentials);
        var root = JObject.Parse(Encoding.UTF8.GetString(data));
        var version = Assert.IsType<JObject>(root["EnvelopeVersion"]);
        Assert.True(JToken.DeepEquals(JObject.Parse("{Major:0,Minor:0,Patch:0,Revision:0}"), version));

        void Import() => HrtDbData.Import(Encoding.UTF8.GetBytes(root.ToString()), DataFormat.Json, credentials);

        version["Revision"] = 1;
        Assert.Equal("Unsupported envelope version.", Assert.Throws<InvalidDataException>(Import).Message);
        version.Remove("Revision");
        Assert.Throws<InvalidDataException>(Import);
        root.Remove("EnvelopeVersion");
        Assert.Throws<InvalidDataException>(Import);
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void ExportImport_Milestones_PreserveCalendarDatesAndMetadata(DataFormat format)
    {
        var profile = new Profile();
        var milestone = new Milestone
        {
            ProfileId = profile.Id, Name = "  Name change  ", Date = new DateOnly(2030, 2, 3),
            Notes = "Personal notes", ArchivedAt = new DateTimeOffset(2030, 2, 4, 0, 0, 0, TimeSpan.Zero),
        };
        var snapshot = new DataSnapshot { Profiles = [profile], Milestones = [milestone] };

        var stored = Assert.Single(HrtDbData.Import(HrtDbData.Export(snapshot, format), format).Milestones);

        Assert.Equal((milestone.Id, milestone.ProfileId, milestone.Name, milestone.Date, milestone.Notes, milestone.ArchivedAt),
            (stored.Id, stored.ProfileId, stored.Name, stored.Date, stored.Notes, stored.ArchivedAt));
    }

    [Theory]
    [InlineData(false, "Sample milestone", false)]
    [InlineData(true, " \t", false)]
    [InlineData(true, "Sample milestone", true)]
    public void Export_InvalidMilestone_IsRejected(bool hasProfile, string name, bool duplicate)
    {
        var profile = new Profile();
        var milestone = new Milestone { ProfileId = profile.Id, Name = name, Date = new DateOnly(2030, 2, 3) };
        var snapshot = new DataSnapshot
        {
            Profiles = hasProfile ? [profile] : [],
            Milestones = duplicate ? [milestone, milestone] : [milestone],
        };

        Assert.Throws<InvalidDataException>(() => HrtDbData.Export(snapshot, DataFormat.Json));
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void StructuredDoseAndModelData_RoundTrips(DataFormat format)
    {
        var profile = new Profile();
        var date = new DateOnly(2026, 1, 1);
        var at = new DateTimeOffset(date, TimeOnly.MinValue, TimeSpan.Zero);
        var template = new MedicationTemplate
        {
            Name = "Example", ProfileId = profile.Id,
            Dose = new()
            {
                Route = RouteOfAdministration.TransdermalGel,
                Administration = new() { Site = new(new("test.site")), Gel = new(100, 1, TopicalProduct.Sunscreen) },
                DirectIngredients = [new("Example", "E", 1)],
            },
        };
        var plan = new MedicationPlan { ProfileId = profile.Id, StartsOn = date, Name = "Example" };
        var dose = template.CreatePlanDose();
        dose.PlanId = plan.Id;
        dose.Recurrence = RecurrenceKind.FixedInterval;
        dose.Interval = TimeSpan.FromHours(84);
        dose.AnchorAt = at;
        plan.Doses.Add(dose);
        var log = new MedicationLog { ProfileId = profile.Id, Date = date };
        log.LinkSchedule(Assert.Single(plan.OccurrencesOn(date)));
        log.RecordAdministration(template.Dose);
        log.EstimationInputs.Add(new("test", "scale", 1.5m));
        var model = new PersonalPkModel
        {
            ProfileId = profile.Id, TargetId = "External", AlgorithmId = "Test", ParameterSetId = "test",
            ModelName = "Sample", ModelVersion = "1",
        };
        var series = new PkParameter
        {
            ModelId = model.Id, Name = "history", Rows = 2, Columns = 2, Shape = ParameterShape.Matrix,
        };
        foreach (var time in new[] { at, at.AddDays(1) })
        {
            for (var i = 0; i < 4; i++)
            {
                series.Values.Add(new() { Row = i / 2, Column = i % 2, At = time, Value = i });
            }
        }
        model.Parameters.Add(series);
        var report = new LabReport
        {
            ProfileId = profile.Id, CollectionDate = date, SourceKind = RecordSourceKind.DocumentExtraction,
            SourceText = "Example", Location = "Region", AssayMethod = "Method",
        };
        var snapshot = new DataSnapshot
        {
            Profiles = [profile], MedicationPlans = [plan], MedicationTemplates = [template], MedicationLogs = [log],
            LabReports = [report], PersonalPkModels = [model],
        };
        var result = HrtDbData.Import(HrtDbData.Export(snapshot, format), format);
        Assert.Equal(series.Values, result.PersonalPkModels.Single().Parameters.Single().Values);
        Assert.Equal(template.Dose.Administration, result.MedicationLogs.Single().PlannedDose!.Administration);
        Assert.Equal(template.Dose.DirectIngredients, result.MedicationTemplates.Single().Dose.DirectIngredients);
        Assert.Equal(dose.Interval, result.MedicationPlans.Single().Doses.Single().Interval);
        Assert.Equal(report.SourceText, result.LabReports.Single().SourceText);
        Assert.Equal(log.EstimationInputs, result.MedicationLogs.Single().EstimationInputs);
        series.Values.RemoveAt(0);
        Assert.Throws<InvalidDataException>(() => HrtDbData.Export(snapshot, format));
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void CalibrationPreferences_PreserveChoiceNamesAndScalarValues(DataFormat format)
    {
        var profile = new Profile();
        var marker = new LabMarker { ProfileId = profile.Id, Code = "E2", DisplayName = "Estradiol" };
        var preference = new EstimationPreference
        {
            ProfileId = profile.Id, TargetId = "Estradiol", AlgorithmId = "DualDepot", MarkerId = marker.Id,
            ParameterSetId = "HRTDB", CalibrationMethodId = "Mcmc",
            Settings =
            [
                new() { Name = "Baseline", DecimalValue = 12.5m, Unit = "pg/mL" },
                new() { Name = "Parameters", TextValue = "AmplitudeClearance" },
                new() { Name = "History", TextValue = "Forward" },
                new() { Name = "Routes", TextValue = "Independent" },
                new() { Name = "Fallback", TextValue = "Population" },
                new() { Name = "Mcmc.Seed", DecimalValue = 0 },
                new() { Name = "Mcmc.ProposalSd", DecimalValue = .125m },
                new() { Name = "CpaInteraction.ApplyCpaInhibitionToEstradiol", BooleanValue = false },
                new() { Name = "CpaInteraction.HalfMaxNgPerMl", DecimalValue = 50, Unit = "ng/mL" },
            ],
        };
        var snapshot = new DataSnapshot
        {
            Profiles = [profile], LabMarkers = [marker], EstimationPreferences = [preference],
        };
        var result = HrtDbData.Import(HrtDbData.Export(snapshot, format), format);
        var stored = Assert.Single(result.EstimationPreferences);
        Assert.Equal(marker.Id, stored.MarkerId);
        Assert.Equal(preference.CalibrationMethodId, stored.CalibrationMethodId);
        Assert.Equal(preference.Settings.OrderBy(s => s.Name), stored.Settings.OrderBy(s => s.Name));
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void ExternalEstimates_PreserveTypedSettingsAndCheckReferences(DataFormat format)
    {
        var profile = new Profile();
        var model = new PersonalPkModel
        {
            ProfileId = profile.Id, TargetId = "External", AlgorithmId = "Example", ParameterSetId = "Example.v1",
            ModelName = "Test", ModelVersion = "1", FittedAt = DateTimeOffset.UtcNow, FitMethod = "Custom",
        };
        var preference = new EstimationPreference
        {
            ProfileId = profile.Id, TargetId = model.TargetId, AlgorithmId = model.AlgorithmId,
            ParameterSetId = model.ParameterSetId, CalibrationMethodId = "External", PersonalPkModelId = model.Id,
            Settings =
            [
                new() { Name = "Scale", DecimalValue = 0, Unit = "1" },
                new() { Name = "Enabled", BooleanValue = false },
                new() { Name = "Mode", TextValue = "Example" },
            ],
        };
        var snapshot = new DataSnapshot
        {
            Profiles = [profile], EstimationPreferences = [preference], PersonalPkModels = [model],
        };
        var result = HrtDbData.Import(HrtDbData.Export(snapshot, format), format);
        Assert.Equal(preference.Settings, Assert.Single(result.EstimationPreferences).Settings);
        model.ArchivedAt = DateTimeOffset.UtcNow;
        Assert.Throws<InvalidDataException>(() => HrtDbData.Export(snapshot, format));
        preference.ArchivedAt = model.ArchivedAt;
        HrtDbData.Export(snapshot, format);
        preference.Settings.Add(new() { Name = "Scale", DecimalValue = 3 });
        Assert.Throws<InvalidDataException>(() => HrtDbData.Export(snapshot, format));
        preference.Settings = [new() { Name = "Invalid", TextValue = "1", DecimalValue = 1 }];
        Assert.Throws<InvalidDataException>(() => HrtDbData.Export(snapshot, format));
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void BodyMeasurements_RequireIndependentUnits(DataFormat format)
    {
        var profile = new Profile();
        var record = new BodyMeasurementRecord
        {
            ProfileId = profile.Id, Date = new DateOnly(2026, 1, 1),
            Bust = 90, BustUnit = LengthUnit.Centimeter, Underbust = 30, UnderbustUnit = LengthUnit.Inch,
            Waist = 68, WaistUnit = LengthUnit.Centimeter, Hips = 37, HipsUnit = LengthUnit.Inch,
        };
        var snapshot = new DataSnapshot { Profiles = [profile], BodyMeasurementRecords = [record] };
        var result = HrtDbData.Import(HrtDbData.Export(snapshot, format), format);
        var stored = Assert.Single(result.BodyMeasurementRecords);
        Assert.Equal((record.BustUnit, record.UnderbustUnit, record.WaistUnit, record.HipsUnit),
            (stored.BustUnit, stored.UnderbustUnit, stored.WaistUnit, stored.HipsUnit));

        record.BustUnit = null;
        Assert.Throws<InvalidDataException>(() => HrtDbData.Export(snapshot, format));
        record.Bust = null;
        record.Underbust = null;
        Assert.Throws<InvalidDataException>(() => HrtDbData.Export(snapshot, format));
        record.UnderbustUnit = null;
        record.Waist = 0;
        Assert.Throws<InvalidDataException>(() => HrtDbData.Export(snapshot, format));
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void ExportImport_EmptySnapshot_RoundTrips(DataFormat format)
    {
        var snapshot = new DataSnapshot();

        var data = HrtDbData.Export(snapshot, format);
        var result = HrtDbData.Import(data, format);

        Assert.False(HrtDbData.IsEncrypted(data, format));
        Assert.Equal(snapshot.GeneralVersion, result.GeneralVersion);
        Assert.Empty(result.Profiles);
        Assert.Equal(snapshot.GeneralVersion, HrtDbData.ReadVersion(data, format));
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void ExportImport_ProfileWithUtcMetadata_RoundTrips(DataFormat format)
    {
        var profileId = Guid.NewGuid();
        var snapshot = new DataSnapshot
        {
            Profiles =
            [
                new Profile
                {
                    Id = profileId,
                    CreatedAt = new DateTimeOffset(2026, 12, 24, 1, 2, 3, TimeSpan.FromHours(8)).AddTicks(1),
                    UpdatedAt = new DateTimeOffset(2026, 12, 24, 2, 3, 4, TimeSpan.Zero),
                    DisplayName = "Test profile",
                    Height = 170.5m,
                    HeightUnit = LengthUnit.Centimeter,
                    Weight = 140.25m,
                    WeightUnit = MassUnit.Pound,
                    DateOfBirth = new DateOnly(1990, 1, 2),
                },
            ],
        };

        var data = HrtDbData.Export(snapshot, format);
        var result = HrtDbData.Import(data, format);

        var profile = Assert.Single(result.Profiles);
        Assert.Equal(profileId, profile.Id);
        Assert.Equal(170.5m, profile.Height);
        Assert.Equal(LengthUnit.Centimeter, profile.HeightUnit);
        Assert.Equal(140.25m, profile.Weight);
        Assert.Equal(MassUnit.Pound, profile.WeightUnit);
        Assert.Equal(snapshot.Profiles[0].DateOfBirth, profile.DateOfBirth);
        Assert.True(profile.CreatedAt.EqualsExact(snapshot.Profiles[0].CreatedAt));
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void ExportImport_GeneralVersion_PreservesMetadataAndComparesComponentsOnly(DataFormat format)
    {
        var snapshot = new DataSnapshot
        {
            GeneralVersion = new GeneralVersion
            {
                Type = VersionType.Release,
                Tag = "release",
                Hash = "hash",
                Build = "build",
                Comment = "comment",
            },
        };

        var data = HrtDbData.Export(snapshot, format);
        if (format == DataFormat.Json)
        {
            var json = System.Text.Encoding.UTF8.GetString(data);
            Assert.Contains("\"GeneralVersion\":{\"Major\":0,\"Minor\":0,\"Patch\":0,\"Revision\":0,\"Type\":\"Release\",\"Tag\":\"release\",\"Hash\":\"hash\",\"Build\":\"build\",\"Comment\":\"comment\"}", json);
        }

        var result = HrtDbData.Import(data, format);
        Assert.Equal(VersionType.Release, result.GeneralVersion.Type);
        Assert.Equal("release", result.GeneralVersion.Tag);
        Assert.Equal("hash", result.GeneralVersion.Hash);
        Assert.Equal("build", result.GeneralVersion.Build);
        Assert.Equal("comment", result.GeneralVersion.Comment);
        Assert.Equal(snapshot.GeneralVersion, result.GeneralVersion);
        Assert.Equal(0, snapshot.GeneralVersion.CompareTo(result.GeneralVersion));
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void ExportImport_DirectAdministrationAndAttachment_PreservesNestedValues(DataFormat format)
    {
        var profileId = Guid.NewGuid();
        var journal = new JournalRecord
        {
            Id = Guid.NewGuid(),
            ProfileId = profileId,
            Date = new DateOnly(2026, 12, 24),
            Content = "Journal entry",
        };
        var log = new MedicationLog
        {
            Id = Guid.NewGuid(),
            ProfileId = profileId,
            Date = new DateOnly(2026, 12, 24),
            EventType = MedicationEventType.Administration,
            Status = MedicationStatus.Completed,
            Route = RouteOfAdministration.Oral,
            Dose = null,
            DoseUnit = null,
        };
        log.CaptureDirectDose([new IngredientAmount("Estradiol", "E2", 1.234567890123456789m)]);

        var snapshot = new DataSnapshot
        {
            Profiles = [new Profile { Id = profileId }],
            MedicationLogs = [log],
            JournalRecords = [journal],
            Attachments =
            [
                new Attachment
                {
                    Id = Guid.NewGuid(),
                    JournalRecordId = journal.Id,
                    FileName = "sample.bin",
                    ContentType = "application/octet-stream",
                    Content = [1, 2, 3, 255],
                },
            ],
        };

        var result = HrtDbData.Import(HrtDbData.Export(snapshot, format), format);

        var expectedSnapshot = snapshot.MedicationLogs[0].Snapshot!;
        var actualSnapshot = result.MedicationLogs[0].Snapshot!;
        Assert.Equal(expectedSnapshot.GenericName, actualSnapshot.GenericName);
        Assert.Equal(expectedSnapshot.SubstanceCode, actualSnapshot.SubstanceCode);
        Assert.Equal(expectedSnapshot.Ingredients[0].CompoundMassMg, actualSnapshot.Ingredients[0].CompoundMassMg);
        Assert.Equal(expectedSnapshot.Ingredients[0].ActiveEquivalentMg, actualSnapshot.Ingredients[0].ActiveEquivalentMg);
        Assert.Equal(expectedSnapshot.Ingredients[0].Conversion, actualSnapshot.Ingredients[0].Conversion);
        Assert.Equal([1, 2, 3, 255], result.Attachments[0].Content);
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void ExportImport_PasswordEncryptedSnapshot_RoundTrips(DataFormat format)
    {
        var credentials = DataEncryptionCredentials.FromPassword("test password");
        var data = HrtDbData.Export(new DataSnapshot(), format, credentials);

        var result = HrtDbData.Import(data, format, credentials);

        Assert.True(HrtDbData.IsEncrypted(data, format));
        Assert.Equal(new GeneralVersion(), result.GeneralVersion);
        Assert.Equal(new GeneralVersion(), HrtDbData.ReadVersion(data, format, credentials));
        Assert.Throws<InvalidDataException>(() => HrtDbData.Import(data, format));
        Assert.Throws<InvalidDataException>(() => HrtDbData.Import(data, format,
            DataEncryptionCredentials.FromPassword("wrong password")));
    }

    [Theory]
    [InlineData(DataFormat.Json)]
    [InlineData(DataFormat.Yaml)]
    [InlineData(DataFormat.Bson)]
    [InlineData(DataFormat.MessagePack)]
    public void ExportImport_ExternalKeyEncryptedSnapshot_RoundTrips(DataFormat format)
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var credentials = DataEncryptionCredentials.FromKey(key);
        var data = HrtDbData.Export(new DataSnapshot(), format, credentials);

        var result = HrtDbData.Import(data, format, credentials);

        Assert.True(HrtDbData.IsEncrypted(data, format));
        Assert.Empty(result.Medications);
    }

    [Fact]
    public void Import_UnknownMember_IsRejected()
    {
        var snapshot = System.Text.Json.Nodes.JsonNode.Parse(HrtDbData.Export(new DataSnapshot(), DataFormat.Json))!.AsObject();
        snapshot["Unknown"] = true;
        var data = System.Text.Encoding.UTF8.GetBytes(snapshot.ToJsonString());

        Assert.Throws<InvalidDataException>(() => HrtDbData.Import(data, DataFormat.Json));
    }

    [Fact]
    public void Import_UnsupportedVersion_IsRejected()
    {
        var data = HrtDbData.Export(new DataSnapshot(), DataFormat.Json);
        var invalid = System.Text.Encoding.UTF8.GetString(data).Replace("\"Major\":0", "\"Major\":1", StringComparison.Ordinal);

        Assert.Throws<InvalidDataException>(() => HrtDbData.Import(
            System.Text.Encoding.UTF8.GetBytes(invalid), DataFormat.Json));
    }
}
