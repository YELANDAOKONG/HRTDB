using HRTDB.Catalog;
using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

using static HRTDB.Domain.Enums.RouteOfAdministration;

namespace HRTDB.Domain.Tests.Models;

public sealed class InjectionRouteTests
{
    [Fact]
    public void Classification_SeparatesInjectionHistoryFromKnownRoutes()
    {
        var routes = Enum.GetValues<RouteOfAdministration>();
        Assert.Equal([IntramuscularInjection, SubcutaneousInjection, UnspecifiedInjection],
            routes.Where(route => route.IsInjection()));
        Assert.Equal([IntramuscularInjection, SubcutaneousInjection],
            routes.Where(route => route.IsSpecifiedInjection()));
        Assert.All(routes, route => Assert.Equal(route.IsInjection() ? "Injection" : route.ToString(),
            route.GetCategory().ToString()));
        Assert.Throws<ArgumentOutOfRangeException>(() => ((RouteOfAdministration)(-1)).GetCategory());
    }

    [Fact]
    public void CommonRoutes_IncludeSpecificProductRoutesAndExcludeUnknowns()
    {
        var entries = MedicationCatalog.Entries.ToDictionary(entry => entry.Code);
        Assert.All(entries.Values, entry => Assert.DoesNotContain(UnspecifiedInjection, entry.CommonRoutes));
        foreach (var preset in BuiltInMedicationCatalog.Entries.Where(p => p.Route.IsInjection() && p.SubstanceCode != null))
        {
            Assert.Contains(preset.Route, entries[preset.SubstanceCode!].CommonRoutes);
        }

        Assert.Equal([Oral, Sublingual, IntramuscularInjection], entries["EV"].CommonRoutes);
        Assert.Equal([Oral, IntramuscularInjection], entries["TU"].CommonRoutes);
        foreach (var code in new[] { "TC", "TE", "LEUP" })
        {
            Assert.Equal([IntramuscularInjection, SubcutaneousInjection], entries[code].CommonRoutes);
        }
    }
}
