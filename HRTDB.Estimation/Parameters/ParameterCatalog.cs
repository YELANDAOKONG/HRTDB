using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using HRTDB.Estimation.Core;

using static HRTDB.Domain.Enums.RouteOfAdministration;

namespace HRTDB.Estimation.Parameters;

// Sources: HRT-Recorder PKSharedCatalog.json/PKcore.swift; Transmtf pk.ts (EU); Oyama t-sc.ts.
// Product restrictions and single-depot reduction are HRTDB choices; see REFERENCES.md.
public static class ParameterCatalog
{
    public const string DefaultId = "HRTDB";

    private const string Recorder = "HRT-Recorder: PKSharedCatalog.json and PKcore.swift";
    private const string Transmtf = "Transmtf: pk.ts, EU_DEPOT_PK";
    private const string Subcutaneous = Recorder + "; Oyama: src/domain/transmasc/t-sc.ts (release rates x 0.5)";

    private static readonly ImmutableArray<RouteParameters> _recorderEntries =
    [
        Injection("EB", EstimationTarget.Estradiol, .9, .144, .114, .09, .041, .10922376473734707),
        Injection("EV", EstimationTarget.Estradiol, .4, .0216, .0138, .07, .041, .062258288229969413),
        Injection("EC", EstimationTarget.Estradiol, .229164549, .005035046, .004510574, .045, .041, .117255838),
        Injection("EN", EstimationTarget.Estradiol, .05, .001, .005, .015, .041, .12),
        Injection("TC", EstimationTarget.Testosterone, .35, .016, .0018, .06, .03, .06775603562678995),
        Injection("TE", EstimationTarget.Testosterone, .35, .022, .0035, .12, .03, .09963018136697789),
        Injection("TU", EstimationTarget.Testosterone, .3, .005, .001127743154530867, .015, .03, .12940928580278235),
        Route("E2", EstimationTarget.Estradiol, Oral, .32, .41, .03),
        // Recorder's oral EV resolver sets k2, but its dispatched Bateman kernel does not use it.
        Route("EV", EstimationTarget.Estradiol, Oral, .05, .41, .03),
        Route("TU", EstimationTarget.Testosterone, Oral, .450550912583251, .44024417908217306,
            .025919316335729803, lag: 2.75) with { BrandName = "TLANDO", StrengthMg = 112.5m, StrengthUnit = MedicationDoseUnit.Capsule },
        new("E2", EstimationTarget.Estradiol, Sublingual, .11, 1.8, .32, 0, .41, 1, .03, 0, 2, Recorder),
        new("EV", EstimationTarget.Estradiol, Sublingual, .11, 1.8, .05, .07, .41, 1, .03, 0, 2, Recorder),
        Route("E2", EstimationTarget.Estradiol, TransdermalGel, .022, .41, .06),
        Route("T", EstimationTarget.Testosterone, TransdermalGel, .05534590723252352, .6, .22613930825011333)
            with { BrandName = "AndroGel", StrengthMg = 16.2m, StrengthUnit = MedicationDoseUnit.Gram },
        Route("E2", EstimationTarget.Estradiol, TransdermalPatch, .0075, .41, 1),
        // Match the labeled product before the generic testosterone route.
        Route("T", EstimationTarget.Testosterone, TransdermalPatch, 0, .6, 3.5078419552373226)
            with { BrandName = "Androderm", PatchReleaseMcgPerDay = 4000 },
        Route("T", EstimationTarget.Testosterone, TransdermalPatch, .0051, .6, 1,
            source: Recorder + "; HRTDB unit exposure for generic patches")
    ];

    /// <summary>Route priors for the default HRTDB set.</summary>
    public static ImmutableArray<RouteParameters> Entries { get; } =
    [
        .. _recorderEntries.Select(entry => entry switch
        {
            { CompoundCode: "E2", Route: TransdermalPatch } => entry with
            {
                FastRate = ReferenceParameterSets.FeatherlineEstradiolPatchRate,
                Source = ReferenceParameterSets.FeatherlinePatch,
            },
            { CompoundCode: "T", Route: TransdermalPatch, BrandName: null } =>
                ReferenceParameterSets.FeatherlineTestosteronePatch(),
            { CompoundCode: "EV", Route: Oral } => entry with
            {
                HydrolysisRate = .07,
                Source = Recorder + "; HRTDB oral EV transit",
            },
            { CompoundCode: "E2", Route: Sublingual } => entry with
            {
                FastFraction = ReferenceParameterSets.KiraHoldTiers.Standard,
                SublingualHoldTiers = ReferenceParameterSets.KiraHoldTiers,
                Source = Recorder + "; Kira: src/pk/vendor/pk.ts (hold tiers only)",
            },
            _ => entry,
        }),
        .. ReferenceParameterSets.OralAntiandrogens(),
        .. ReferenceParameterSets.KiraNasalAndImplant,
        Injection("EU", EstimationTarget.Estradiol, 1, .00082, 0, 2, .41, .542, Transmtf),
        Injection("TC", EstimationTarget.Testosterone, .35, .008, .0009, .06, .03, .06775603562678995,
            Subcutaneous, SubcutaneousInjection),
        Injection("TE", EstimationTarget.Testosterone, .35, .011, .00175, .12, .03, .09963018136697789,
            Subcutaneous, SubcutaneousInjection),
    ];

    public static ImmutableArray<LayeredGelParameters> LayeredGels { get; } =
    [
        LayeredGel("Oestrogel", .6m, 750, 1.5, .140, 1.260),
        LayeredGel("EstroGel", .6m, 750, 1.5, .140, 1.260),
        LayeredGel("Estreva", 1m, 400, 1.5, .154, 1.246)
    ];

    internal static SublingualTiers StandardTiers { get; } = new(.01, .04, .11, .18);

    private static readonly ImmutableArray<ParameterSet> _sets =
    [
        new(new(DefaultId, "HRTDB baseline", "Recorder 6136f48; Transmtf 8c9abdd; Oyama e019def; Kira d9967b0; Featherline 4c92295; nasal and implant Kira 668cd75",
                "Mixed population priors with Kira E2 hold tiers and E2/T nasal and implant models; Featherline patch priors and a dedicated Androderm 4 mg/day entry."),
            Entries, StandardTiers, LayeredGelRoute("Transmtf: pk.ts, CorePK and GEL_PRODUCTS"), LayeredGels),
        .. ReferenceParameterSets.Create(_recorderEntries, StandardTiers),
    ];

    public static ImmutableArray<ParameterSetInfo> AvailableSets { get; } = [.. _sets.Select(set => set.Info)];

    internal static ParameterSet? Find(string id) => _sets.FirstOrDefault(set => set.Info.Id == id);

    internal static bool IsDepot(RouteOfAdministration route) => route.IsSpecifiedInjection();

    internal static string? CanonicalCompoundCode(string? code) =>
        code is null ? null : PkRouteAdjustment.NormalizeCode(code);

    internal static RouteParameters Injection(string code, EstimationTarget hormone, double fraction, double fast, double slow,
        double hydrolysis, double elimination, double exposure, string source = Recorder,
        RouteOfAdministration route = IntramuscularInjection, double litersPerKg = 2) =>
        new(code, hormone, route, fraction, fast, slow, hydrolysis, elimination, exposure, exposure, 0, litersPerKg, source);

    internal static RouteParameters Route(string code, EstimationTarget hormone, RouteOfAdministration route, double absorption,
        double elimination, double exposure, double hydrolysis = 0, double lag = 0, string source = Recorder,
        double litersPerKg = 2) =>
        new(code, hormone, route, 1, absorption, 0, hydrolysis, elimination, exposure, 0, lag, litersPerKg, source);

    internal static RouteParameters LayeredGelRoute(string source) =>
        Route("E2", EstimationTarget.Estradiol, TransdermalGel, absorption: 0, elimination: .41, exposure: 0, source: source);

    private static LayeredGelParameters LayeredGel(string brand, decimal strength, double area, double dose,
        double penetration, double loss) => new(brand, strength, area, dose, penetration, loss, .022,
            "Transmtf: pk.ts, GEL_PRODUCTS and resolveGelKinetics");
}
