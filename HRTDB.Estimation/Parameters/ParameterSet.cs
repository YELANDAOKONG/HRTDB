using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Estimation.Core;

namespace HRTDB.Estimation.Parameters;

internal sealed record ParameterSet(ParameterSetInfo Info, ImmutableArray<RouteParameters> Entries,
    SublingualTiers? Sublingual = null, RouteParameters? LayeredGelRoute = null,
    ImmutableArray<LayeredGelParameters> LayeredGels = default)
{
    public IEnumerable<RouteParameters> EntriesFor(EstimationModel model)
    {
        if (model != EstimationModel.DualDepotWithLayeredGel)
        {
            return Entries;
        }

        var entries = Entries.Where(entry => entry is not
            { Target: EstimationTarget.Estradiol, Route: RouteOfAdministration.TransdermalGel });
        return LayeredGelRoute is { } gel ? entries.Append(gel) : entries;
    }
}
