using System.Collections.Frozen;

using HRTDB.Domain.Models;

namespace HRTDB.Estimation.Core;

/// <summary>An immutable dispatch table for algorithms sharing an input and output type.</summary>
public sealed class EstimationEngine<TInput, TOutput>
{
    public delegate TOutput Algorithm(EstimationPreference preference, PersonalPkModel? model, TInput input);

    private readonly FrozenDictionary<string, Algorithm> _algorithms;

    public EstimationEngine(IReadOnlyDictionary<string, Algorithm> algorithms)
    {
        _algorithms = algorithms.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public TOutput Run(EstimationPreference preference, TInput input, PersonalPkModel? model = null)
    {
        ArgumentNullException.ThrowIfNull(preference);
        if (preference.ProfileId == Guid.Empty || preference.ArchivedAt.HasValue || !preference.HasValidSettings() ||
            !preference.Matches(model) || model is not null && (!model.HasValidDefinition() ||
            model.RouteAdjustments.Any(a => a.ModelId != model.Id || !a.HasValidSettings())))
        {
            throw new ArgumentException("Invalid preference or selected revision.", nameof(preference));
        }
        if (!_algorithms.TryGetValue(preference.AlgorithmId, out var algorithm))
        {
            throw new ArgumentException("Unregistered estimation algorithm.", nameof(preference));
        }
        return algorithm(preference, model, input);
    }
}
