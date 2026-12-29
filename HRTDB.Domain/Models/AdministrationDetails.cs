using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>Recorded facts. Omitted details are unknown, never assumed defaults.</summary>
public sealed record AdministrationDetails
{
    public AdministrationSite? Site { get; init; }
    public GelDetails? Gel { get; init; }
    public SublingualDetails? Sublingual { get; init; }
    public PatchDetails? Patch { get; init; }

    public AdministrationDetails Copy() => this with
    {
        Site = Site is null ? null : Site with { },
        Gel = Gel is null ? null : Gel with { },
        Patch = Patch is null ? null : Patch with { },
        Sublingual = Sublingual is null ? null : Sublingual with { },
    };

    public bool IsValidFor(RouteOfAdministration route)
    {
        if (!Enum.IsDefined(route) || (Site is { } site && (site.Region is null ||
            (site.Side is { } side && !Enum.IsDefined(side)) ||
            (site.Description != null && string.IsNullOrWhiteSpace(site.Description)))))
        {
            return false;
        }

        return (Gel is null || (route == RouteOfAdministration.TransdermalGel &&
                Gel.AreaCm2 is not <= 0 && Gel.WashAfterHours is not < 0 &&
                (Gel.ProductName == null || (Gel.CoApplied != null && !string.IsNullOrWhiteSpace(Gel.ProductName))) &&
                Gel != new GelDetails())) &&
            (Sublingual is null || (route == RouteOfAdministration.Sublingual && Sublingual.DurationMinutes > 0)) &&
            (Patch is null || (route == RouteOfAdministration.TransdermalPatch && Patch != new PatchDetails() &&
                Patch.ReleaseMcgPerDay is not <= 0 && Patch.PlannedWearHours is not <= 0));
    }
}
