using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Domain.UnitConversion;
using HRTDB.Estimation.Core;
using HRTDB.Estimation.Diagnostics;
using HRTDB.Estimation.Modeling;

namespace HRTDB.Estimation.Calibration;

// Sources: Featherline PkCalibrationEvidence.kt (sample dispositions), Kira src/pk/index.ts
// (separate endogenous baseline), and HRT-Recorder PKcore.swift (exact collection-time evaluation).
internal static class LabEvidence
{
    public static ImmutableArray<LabDiagnostic> Collect(EstimationRequest request, DoseHistory history,
        IEnumerable<LabReport> reports, LabUnit unit)
    {
        var results = ImmutableArray.CreateBuilder<LabDiagnostic>();
        var seen = new HashSet<Guid>();
        foreach (var report in reports.Where(report => report.ProfileId == request.ProfileId))
        {
            var collected = Instant(report.CollectionDate, report.CollectionTime);
            var issued = Instant(report.ReportDate, report.ReportTime);
            foreach (var item in report.Items.Where(item => item.MarkerId == request.LabMarkerId))
            {
                if (!seen.Add(item.Id))
                {
                    throw new ArgumentException("Provide at most one version of each laboratory result.", nameof(reports));
                }

                results.Add(Assess(request, history, report, item, collected, issued, unit));
            }
        }

        return [.. results.OrderBy(result => result.CollectedAt).ThenBy(result => result.ItemId)];
    }

    private static LabDiagnostic Assess(EstimationRequest request, DoseHistory history, LabReport report,
        LabItem item, DateTimeOffset? collected, DateTimeOffset? issued, LabUnit unit)
    {
        var cutoff = request.AsOf;
        LabDiagnostic Exclude(LabDisposition reason, double? observed = null) => new(item.Id, collected, reason, observed);

        if (collected > cutoff || issued > cutoff || report.CreatedAt > cutoff || item.CreatedAt > cutoff ||
            report.ArchivedAt <= cutoff || item.ArchivedAt <= cutoff)
        {
            return Exclude(LabDisposition.NotAvailableAtCutoff);
        }

        if (DoseHistory.HasUnverifiableVersion(report, cutoff) || DoseHistory.HasUnverifiableVersion(item, cutoff) ||
            item.ReviewedAt > cutoff)
        {
            return Exclude(LabDisposition.VersionUnverifiable);
        }

        if (request.Calibration == CalibrationMethod.None)
        {
            return Exclude(LabDisposition.NotRequested);
        }

        if (collected is null)
        {
            return Exclude(LabDisposition.UnknownCollectionTime);
        }

        if (issued is null || issued < collected)
        {
            return Exclude(LabDisposition.UnknownOrInvalidReportTime);
        }

        if (item.ReportId != report.Id)
        {
            return Exclude(LabDisposition.MismatchedReport);
        }

        if (report.Specimen?.Trim().ToUpperInvariant() is not (null or "" or "BLOOD" or "SERUM" or "PLASMA"))
        {
            return Exclude(LabDisposition.UnsupportedSpecimen);
        }

        if (item.CalibrationReview == CalibrationReview.Excluded)
        {
            return Exclude(LabDisposition.ExcludedByReview);
        }

        var reported = item.ReportedValue.AsSpan().TrimStart();
        if (item.Value is not > 0 || item.Value < item.DetectionLimit || item.Value < item.QuantificationLimit ||
            !reported.IsEmpty && reported[0] is '<' or '>' or '≤' or '≥')
        {
            return Exclude(LabDisposition.NonQuantitativeResult);
        }

        if (item.Unit is not { } sourceUnit || !Enum.IsDefined(sourceUnit))
        {
            return Exclude(LabDisposition.UnsupportedUnit);
        }

        var weight = request.Target == EstimationTarget.Estradiol
            ? LabUnitConverter.MolecularWeights.Estradiol : LabUnitConverter.MolecularWeights.Testosterone;
        double value;
        try
        {
            value = (double)LabUnitConverter.Convert(item.Value.Value, sourceUnit, unit, weight);
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentOutOfRangeException or OverflowException)
        {
            return Exclude(LabDisposition.UnsupportedUnit);
        }

        if (value <= request.Baseline)
        {
            return Exclude(LabDisposition.AtOrBelowBaseline, value);
        }

        if (!history.CanCalibrateAt(collected.Value))
        {
            return Exclude(LabDisposition.IncompleteDoseHistory, value);
        }

        // Avoid converting an effectively zero predicted exposure into a large log ratio.
        var minimum = request.CalibrationOptions.MinimumContributionFor(request.Target);
        var contribution = history.At(collected.Value, 1);
        if (contribution < minimum)
        {
            return Exclude(LabDisposition.InsufficientDrugContribution, value);
        }
        if (request.CalibrationOptions.Routes == RouteStrategy.Isolated &&
            !history.Routes.Any(route => history.Contribution(collected.Value, route, 1, 1) >=
                request.CalibrationOptions.IsolationFraction * contribution))
        {
            return Exclude(LabDisposition.MixedRouteExposure, value);
        }
        return new(item.Id, collected, LabDisposition.Used, value)
        {
            AvailableAt = new[] { issued.Value, report.CreatedAt, report.UpdatedAt, item.CreatedAt,
                item.UpdatedAt, item.ReviewedAt ?? issued.Value }.Max()
        };
    }

    private static DateTimeOffset? Instant(DateOnly? date, TimeOnly? time) =>
        date is { } day && time is { } clock ? new DateTimeOffset(day, clock, TimeSpan.Zero) : null;
}
