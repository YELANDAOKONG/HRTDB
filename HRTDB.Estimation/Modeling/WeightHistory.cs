using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Domain.UnitConversion;
using HRTDB.Estimation.Core;

namespace HRTDB.Estimation.Modeling;

internal sealed class WeightHistory
{
    private readonly SortedList<DateTimeOffset, double> _weights = [];
    private readonly double _fallback;

    public WeightHistory(EstimationRequest request, IEnumerable<MedicationLog> events)
    {
        _fallback = request.BodyWeightKg;
        var measurements = request.WeightHistory.Where(r => r.ProfileId == request.ProfileId &&
            r.Time.HasValue && r.Weight.HasValue && Available(r));
        foreach (var row in measurements)
        {
            var at = new DateTimeOffset(row.Date, row.Time!.Value, TimeSpan.Zero);
            if (at <= request.AsOf)
            {
                var unit = row.WeightUnit ?? throw new ArgumentException("Missing measurement weight unit.");
                Add(at, MeasurementUnitConverter.ConvertMass(row.Weight!.Value, unit, MassUnit.Kilogram));
            }
        }

        var measured = _weights.Keys.ToHashSet();
        foreach (var log in events.Where(l => l.BodyWeightKg.HasValue && l.Time.HasValue &&
            !l.IsTimestampEstimated && l.Status == MedicationStatus.Completed && Available(l)))
        {
            var at = new DateTimeOffset(log.Date, log.Time!.Value, TimeSpan.Zero);
            if (at <= request.AsOf && !measured.Contains(at))
            {
                Add(at, log.BodyWeightKg!.Value);
            }
        }

        bool Available(TrackedRecord row) => row.CreatedAt <= request.AsOf && row.UpdatedAt <= request.AsOf &&
            !(row.ArchivedAt <= request.AsOf);
    }

    private void Add(DateTimeOffset at, decimal weight)
    {
        if (weight < 1 || (_weights.TryGetValue(at, out var current) && current != (double)weight))
        {
            throw new ArgumentException("Invalid or conflicting weight observations.");
        }
        _weights[at] = (double)weight;
    }

    public double At(DateTimeOffset at)
    {
        var low = 0;
        var high = _weights.Count;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (_weights.Keys[mid] <= at)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }
        return low == 0 ? _fallback : _weights.Values[low - 1];
    }
}
