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
        var interaction = request.CpaInteraction;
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
                case "CpaInteraction.ApplyEstradiolAmplitudeToCpa":
                    interaction = interaction with { ApplyEstradiolAmplitudeToCpa = Flag(setting) };
                    break;
                case "CpaInteraction.ApplyCpaInhibitionToEstradiol":
                    interaction = interaction with { ApplyCpaInhibitionToEstradiol = Flag(setting) };
                    break;
                case "CpaInteraction.MaximumInhibition":
                    interaction = interaction with { MaximumInhibition = Number(setting) };
                    break;
                case "CpaInteraction.HalfMaxNgPerMl":
                    interaction = interaction with { HalfMaxNgPerMl = Number(setting, "ng/mL") };
                    break;
                case "CpaInteraction.HillExponent":
                    interaction = interaction with { HillExponent = Number(setting) };
                    break;
                case "History": options = options with { History = Choice<CalibrationHistory>(setting) }; break;
                case "Routes": options = options with { Routes = Choice<RouteStrategy>(setting) }; break;
                case "Fallback": options = options with { Fallback = Choice<FitFallback>(setting) }; break;
                case "Parameters": options = options with { Parameters = Choice<FitParameters>(setting) }; break;
                case "MaximumClearanceFold": options = options with { MaximumClearanceFold = Number(setting) }; break;
                case "MinimumClusters": options = options with { MinimumClusters = Integer(setting) }; break;
                case "IsolationFraction": options = options with { IsolationFraction = Number(setting) }; break;
                case "PriorLogSd": options = options with { PriorLogSd = Number(setting) }; break;
                case "CredibleMass": options = options with { CredibleMass = Number(setting) }; break;
                case "Mipd.Iterations": options = options with { Mipd = options.Mipd with { Iterations = Integer(setting) } }; break;
                case "HybridMipd.Iterations": options = options with { HybridMipd = options.HybridMipd with { Iterations = Integer(setting) } }; break;
                case "HybridMipd.MemoryDays": options = options with { HybridMipd = options.HybridMipd with { MemoryDays = Number(setting) } }; break;
                case "Ekf.ProcessSdPerDay": options = options with { Ekf = options.Ekf with { ProcessSdPerDay = Number(setting) } }; break;
                case "OuKalman.MemoryDays": options = options with { OuKalman = options.OuKalman with { MemoryDays = Number(setting) } }; break;
                case "FullBayes.Draws": options = options with { FullBayes = options.FullBayes with { Draws = Integer(setting) } }; break;
                case "FullBayes.Seed": options = options with { FullBayes = options.FullBayes with { Seed = Integer(setting) } }; break;
                case "FullBayes.DriftSdPerYear": options = options with { FullBayes = options.FullBayes with { DriftSdPerYear = Number(setting) } }; break;
                case "Mcmc.Draws": options = options with { Mcmc = options.Mcmc with { Draws = Integer(setting) } }; break;
                case "Mcmc.Warmup": options = options with { Mcmc = options.Mcmc with { Warmup = Integer(setting) } }; break;
                case "Mcmc.Seed": options = options with { Mcmc = options.Mcmc with { Seed = Integer(setting) } }; break;
                case "Mcmc.ProposalSd": options = options with { Mcmc = options.Mcmc with { ProposalSd = Number(setting) } }; break;
                case "Mcmc.MaxEvaluations": options = options with { Mcmc = options.Mcmc with { MaxEvaluations = Integer(setting) } }; break;
                default: throw new ArgumentException($"Unknown setting {setting.Name}.");
            }
        }
        return HormoneEstimator.Run(request with { CalibrationOptions = options, CpaInteraction = interaction },
            input.MedicationLogs, input.LabReports, input.CancellationToken);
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

    private static bool Flag(EstimationSetting setting) =>
        setting.Unit is null && setting.BooleanValue is { } flag ? flag : throw new ArgumentException("Expected a Boolean.");

    private static T Choice<T>(EstimationSetting setting) where T : struct, Enum =>
        setting.Unit is null && setting.TextValue is { } id ? Parse<T>(id) : throw new ArgumentException("Expected a named choice.");

    private static int Integer(EstimationSetting setting) =>
        setting.DecimalValue is { } n && n == decimal.Truncate(n) && n >= 0 && n <= int.MaxValue &&
        setting.Unit is null or "1" ? (int)n : throw new ArgumentException("Expected a nonnegative integer.");

    private static double Number(EstimationSetting setting, string unit = "1") =>
        setting.DecimalValue is { } n && (setting.Unit is null || setting.Unit == unit)
            ? (double)n : throw new ArgumentException($"Expected decimal {setting.Name} in {unit}.");

    private static T Parse<T>(string id) where T : struct, Enum =>
        Enum.TryParse<T>(id, out var result) && Enum.GetName(result) == id
            ? result : throw new ArgumentException($"Unknown {typeof(T).Name} ID.");
}
