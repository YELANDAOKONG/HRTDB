using static HRTDB.Domain.Enums.RouteOfAdministration;

namespace HRTDB.Domain.Enums;

public static class RouteOfAdministrationExtensions
{
    /// <summary>Groups injections without inferring a specific route for an incomplete record.</summary>
    public static RouteCategory GetCategory(this RouteOfAdministration route) => route switch
    {
        IntramuscularInjection or SubcutaneousInjection or UnspecifiedInjection => RouteCategory.Injection,
        Oral => RouteCategory.Oral,
        Sublingual => RouteCategory.Sublingual,
        Buccal => RouteCategory.Buccal,
        TransdermalPatch => RouteCategory.TransdermalPatch,
        TransdermalGel => RouteCategory.TransdermalGel,
        Vaginal => RouteCategory.Vaginal,
        Rectal => RouteCategory.Rectal,
        Intranasal => RouteCategory.Intranasal,
        Implant => RouteCategory.Implant,
        _ => throw new ArgumentOutOfRangeException(nameof(route))
    };

    public static bool IsInjection(this RouteOfAdministration route) =>
        route.GetCategory() == RouteCategory.Injection;

    /// <summary>A known injection route does not imply that a particular model supports it.</summary>
    public static bool IsSpecifiedInjection(this RouteOfAdministration route) =>
        route.IsInjection() && route != UnspecifiedInjection;
}
