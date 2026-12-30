using HRTDB.Domain.Models;
using HRTDB.Estimation.Calibration;
using HRTDB.Estimation.Parameters;

namespace HRTDB.Estimation.Core;

internal static class ConcentrationEngine
{
    internal static EstimationResult Estimate(EstimationPreference preference, PersonalPkModel? model, ConcentrationInput input)
    {
        var target = Parse<EstimationTarget>(preference.TargetId);
        var algorithm = Parse<EstimationModel>(preference.AlgorithmId);
        var calibration = Parse<CalibrationMethod>(preference.CalibrationMethodId);
        if (ParameterCatalog.Find(preference.ParameterSetId)?.Entries.Any(e => e.Target == target) != true)
        {
            throw new ArgumentException("Unsupported parameter set for target.", nameof(preference));
        }
        var unit = target switch
        {
            EstimationTarget.Estradiol => "pg/mL",
            EstimationTarget.Testosterone => "ng/dL",
            _ => "ng/mL",
        };
        var request = new EstimationRequest(preference.ProfileId, target, input.AsOf, input.BodyWeightKg,
            algorithm, calibration, preference.MarkerId)
        {
            WeightHistory = [.. input.WeightHistory ?? []],
            ParameterSetId = preference.ParameterSetId,
            RouteAdjustments = [.. (model?.RouteAdjustments ?? []).Where(a => a.ArchivedAt is null).Select(Adjustment)],
            LimitOpenPatchWearToCutoff = input.LimitOpenPatchWearToCutoff,
        };
        var options = request.CalibrationOptions;
        foreach (var setting in preference.Settings)
        {
            switch (setting.Name)
            {
                case "Baseline": request = request with { Baseline = Number(setting, unit) }; break;
                case "Shbg": request = request with { ShbgNmolPerL = Number(setting, "nmol/L") }; break;
                case "Albumin": request = request with { AlbuminGPerDl = Number(setting, "g/dL") }; break;
                case "MaximumAmplitudeFold": options = options with { MaximumAmplitudeFold = Number(setting) }; break;
                case "MaximumAbsorptionFold": options = options with { MaximumAbsorptionFold = Number(setting) }; break;
                case "LogResidualScale": options = options with { LogResidualScale = Number(setting) }; break;
                case "MinimumDrugContribution": options = options with { MinimumDrugContribution = Number(setting, unit) }; break;
                case "SampleClusterHours":
                    var hours = Number(setting, "h");
                    if (hours < 1d / TimeSpan.TicksPerHour || hours * TimeSpan.TicksPerHour >= long.MaxValue)
                    {
                        throw new ArgumentOutOfRangeException(nameof(preference));
                    }
                    options = options with { SampleClusterWidth = TimeSpan.FromTicks((long)(hours * TimeSpan.TicksPerHour)) };
                    break;
                case "MinimumAbsorptionClusters":
                    var count = Number(setting);
                    if (count < 3 || count > int.MaxValue || (int)count != setting.DecimalValue)
                    {
                        throw new ArgumentOutOfRangeException(nameof(preference));
                    }
                    options = options with { MinimumAbsorptionClusters = (int)count };
                    break;
                default: throw new ArgumentException($"Unknown setting {setting.Name}.");
            }
        }
        return HormoneEstimator.Run(request with { CalibrationOptions = options }, input.MedicationLogs, input.LabReports);
    }

    private static RouteAdjustment Adjustment(PkRouteAdjustment row)
    {
        var adjustment = new RouteAdjustment(row.CompoundCode, row.Route, row.Source) { MedicationId = row.MedicationId };
        foreach (var setting in row.Settings)
        {
            var value = Number(setting);
            adjustment = setting.Name switch
            {
                "AbsorptionRateMultiplier" => adjustment with { AbsorptionRateMultiplier = value },
                "HydrolysisRateMultiplier" => adjustment with { HydrolysisRateMultiplier = value },
                "EliminationRateMultiplier" => adjustment with { EliminationRateMultiplier = value },
                "ExposureMultiplier" => adjustment with { ExposureMultiplier = value },
                "GelPenetrationMultiplier" => adjustment with { GelPenetrationMultiplier = value },
                "GelSurfaceLossMultiplier" => adjustment with { GelSurfaceLossMultiplier = value },
                "FastFraction" => adjustment with { FastFraction = value },
                _ => throw new ArgumentException($"Unknown adjustment {setting.Name}."),
            };
        }
        return adjustment;
    }

    private static double Number(EstimationSetting setting, string unit = "1") =>
        setting.DecimalValue is { } n && (setting.Unit is null || setting.Unit == unit)
            ? (double)n : throw new ArgumentException($"Expected decimal {setting.Name} in {unit}.");

    private static T Parse<T>(string id) where T : struct, Enum =>
        Enum.TryParse<T>(id, out var result) && Enum.GetName(result) == id
            ? result : throw new ArgumentException($"Unknown {typeof(T).Name} ID.");
}
