using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using HRTDB.Estimation.Core;

using static HRTDB.Domain.Enums.RouteOfAdministration;
using static HRTDB.Estimation.Parameters.ParameterCatalog;

namespace HRTDB.Estimation.Parameters;

// Sources: Recorder PKSharedCatalog.json/PKcore.swift; Transmtf pk.ts; Kira src/pk/vendor/pk.ts;
// Oyama src/domain/constants.ts and route modules; Featherline PkSimulation.kt. See REFERENCES.md for revisions and limits.
internal static class ReferenceParameterSets
{
    private const string Transmtf = "Transmtf: pk.ts";
    private const string Kira = "Kira: src/pk/vendor/pk.ts";
    private const string Oyama = "Oyama: src/domain/constants.ts and route modules";
    private const string Featherline = "Featherline: PkSimulation.kt, PkCatalog";

    private const string OyamaPatch = "Oyama ae52f34: constants.ts and patch modules";
    internal const string FeatherlinePatch = "Featherline 4c92295: PkSimulationCore.kt";
    internal const double FeatherlineEstradiolPatchRate = .0035;

    private const string KiraNasalAndImplantSource = "Kira 668cd75: logic.ts";

    internal static RouteParameters FeatherlineTestosteronePatch() =>
        Route("T", EstimationTarget.Testosterone, TransdermalPatch, .0096, .55, 1, source: FeatherlinePatch, litersPerKg: 1.3);

    internal static SublingualTiers KiraHoldTiers { get; } = new(.0075, .03, .06, .1125);

    internal static ImmutableArray<RouteParameters> KiraNasalAndImplant { get; } =
    [
        Route("E2", EstimationTarget.Estradiol, Intranasal, absorption: 3, elimination: .41, exposure: .25,
            source: KiraNasalAndImplantSource),
        Route("T", EstimationTarget.Testosterone, Intranasal, absorption: 2, elimination: .5, exposure: .08,
            source: KiraNasalAndImplantSource, litersPerKg: 1),
        Route("E2", EstimationTarget.Estradiol, Implant, absorption: 0, elimination: .41, exposure: 1,
            source: KiraNasalAndImplantSource) with { DefaultImplantReleaseHours = 180 * 24 },
        Route("T", EstimationTarget.Testosterone, Implant, absorption: 0, elimination: .5, exposure: 1,
            source: KiraNasalAndImplantSource, litersPerKg: 1) with { DefaultImplantReleaseHours = 24 / .0065 },
    ];

    internal static ImmutableArray<ParameterSet> Create(ImmutableArray<RouteParameters> recorderEntries, SublingualTiers standardTiers) =>
    [
        new(new("Recorder", "HRT-Recorder", "HRT-Recorder 6136f48",
                "E2 and T population PK; patches, TLANDO and AndroGel 1.62%. No SC depot or layered gel."),
            [.. recorderEntries.Select(entry => entry is { CompoundCode: "EC", Route: IntramuscularInjection }
                ? entry with { RequiresOilVehicle = true } : entry)], standardTiers),
        new(new("Transmtf", "Transmtf HRT Tracker", "Transmtf 8c9abdd",
                "Oral CPA and BICA, E2 population PK; oil-depot assumptions, patches and named layered gels. No T."),
            [.. VendorAntiandrogens(Transmtf),
                .. EstradiolDepots(Transmtf, eb: .1092, ev: .0623, ec: .1173, en: .12),
                EstradiolRoute(Transmtf, "E2", Oral, .32, .03), EstradiolRoute(Transmtf, "EV", Oral, .05, .03),
                EstradiolRoute(Transmtf, "E2", TransdermalPatch, .0075, 1),
                SublingualRoute(Transmtf, "E2", .11, .32),
                SublingualRoute(Transmtf, "EV", .11, .05, hydrolysis: .07) with { SlowTransitRate = .07 }],
            standardTiers, LayeredGelRoute(Transmtf), NamedGels(Transmtf)),
        new(new("Kira", "Kira HRT Tracker", "Kira d9967b0; patches a7d3fa1; nasal and implant Kira 668cd75",
                "Oral CPA and BICA, E2 population PK, and E2 and T nasal and implant models. E2 includes oil depots, patches and named layered gels; volume blends from a 45 kg floor to recorded weight at 48 kg."),
            [.. VendorAntiandrogens(Kira),
                .. KiraNasalAndImplant,
                .. EstradiolDepots(Kira, eb: .078, ev: .078, ec: .078, en: .078),
                EstradiolRoute(Kira, "E2", Oral, .045, .03), EstradiolRoute(Kira, "EV", Oral, .045, .03),
                EstradiolRoute("Kira a7d3fa1: src/pk/vendor/pk.ts", "E2", TransdermalPatch, .0035, 1),
                SublingualRoute(Kira, "E2", KiraHoldTiers.Standard, .045, fastElimination: 1.2, recycling: .004),
                SublingualRoute(Kira, "EV", KiraHoldTiers.Standard, .045, fastElimination: 1.2, recycling: .004)],
            KiraHoldTiers, LayeredGelRoute(Kira), NamedGels(Kira)),
        new(new("Oyama", "Oyama's HRT Tracker", "Oyama e019def; patches ae52f34",
                "Oral CPA and BICA, E2 and T population priors at reference clearance; no age or allometric clearance, no layered gel."),
            OyamaEntries(), standardTiers),
        new(new("Featherline", "Featherline", "Featherline 41490a5; patches 4c92295",
                "E2 priors with a fixed sublingual fraction and first-order gel. E2 and T patches."),
            [.. EstradiolDepots(Featherline, eb: .078, ev: .078, ec: .078, en: .078),
                EstradiolRoute(Featherline, "E2", Oral, .045, .03), EstradiolRoute(Featherline, "EV", Oral, .045, .03),
                EstradiolRoute(FeatherlinePatch, "E2", TransdermalPatch, FeatherlineEstradiolPatchRate, 1),
                FeatherlineTestosteronePatch(),
                EstradiolRoute(Featherline, "E2", TransdermalGel, .04, .06),
                SublingualRoute(Featherline, "E2", .08, .045, fastElimination: 1.2, recycling: .004),
                SublingualRoute(Featherline, "EV", .08, .045, fastElimination: 1.2, recycling: .004)]),
    ];

    private static ImmutableArray<RouteParameters> EstradiolDepots(string source, double eb, double ev,
        double ec, double en) =>
    [
        Injection("EB", EstimationTarget.Estradiol, .9, .144, .114, .09, .041, eb, source),
        Injection("EV", EstimationTarget.Estradiol, .4, .0216, .0138, .07, .041, ev, source),
        Injection("EC", EstimationTarget.Estradiol, .229164549, .005035046, .004510574, .045, .041, ec, source)
            with { RequiresOilVehicle = true },
        Injection("EN", EstimationTarget.Estradiol, .05, .001, .005, .015, .041, en, source),
        Injection("EU", EstimationTarget.Estradiol, 0, .00082, .00082, 2, .41, .542, source),
    ];

    // Transmtf and Kira use the same CPA_2COMP_PK and BICA_PK.
    private static ImmutableArray<RouteParameters> VendorAntiandrogens(string source)
    {
        const double alpha = .20;
        const double beta = .01579;
        const double k21 = .04;
        // Central response to absorbed CPA decomposes into two elimination phases.
        const double fastWeight = (alpha - k21) / (alpha - beta);
        return
        [
            new("CPA", EstimationTarget.CyproteroneAcetate, Oral, fastWeight, .60, .60, 0, beta,
                .88, .88, 0, 2.666, source) { FastEliminationRate = alpha },
            new("BICA", EstimationTarget.Bicalutamide, Oral, 1, .10, 0, 0, Math.Log(2) / (5.8 * 24),
                1, 0, 0, 0, source) { FixedVolumeLiters = 50.2 },
        ];
    }

    // Oyama src/domain/transfem/{cpa,bica}-oral.ts. CPA shares one input rate
    // across two elimination phases. BICA uses the simulation volume from constants.ts.
    internal static ImmutableArray<RouteParameters> OralAntiandrogens()
    {
        var terminalRate = Math.Log(2) / 43.9;
        const double fastWeight = 5.2786;
        var slowWeight = (14 / (.0035 * 60) - fastWeight / .25) * terminalRate;
        return
        [
            new("CPA", EstimationTarget.CyproteroneAcetate, Oral, .5, .5, .5, 0, terminalRate,
                2 * .88 * fastWeight, 2 * .88 * slowWeight, 0, 14, Oyama) { FastEliminationRate = .25 },
            // Absorption rate solves log(ka/ke)/(ka-ke) = 31 hours.
            new("BICA", EstimationTarget.Bicalutamide, Oral, 1, .10256574386709566, 0, 0,
                Math.Log(2) / (5.8 * 24), 1, 0, 0, 2.295, Oyama),
        ];
    }

    private static ImmutableArray<RouteParameters> OyamaEntries()
    {
        const double tDepotElimination = .035;
        var tuRelease = Math.Log(2) / (50 * 24);
        var estroneTransit = Math.Log(2) / 14.36;
        var e2Depot = EstradiolDepots(Oyama, eb: .1092, ev: .0623, ec: .1173, en: .12);
        var tc = Injection("TC", EstimationTarget.Testosterone, .35, .025, .005, .2, tDepotElimination, .043, Oyama, litersPerKg: 1);
        var te = Injection("TE", EstimationTarget.Testosterone, .4, .035, .008, .2, tDepotElimination, .043, Oyama, litersPerKg: 1);
        return
        [
            .. OralAntiandrogens(),
            .. e2Depot.Where(entry => entry.CompoundCode != "EU"),
            Injection("EU", EstimationTarget.Estradiol, .08, .006, .0022, .012, .041, .04, Oyama),
            tc, te, Injection("TU", EstimationTarget.Testosterone, 0, tuRelease, tuRelease, .036, tDepotElimination, .043, Oyama, litersPerKg: 1),
            OyamaSubcutaneous(tc), OyamaSubcutaneous(te),
            EstradiolRoute(Oyama, "E2", Oral, .32, .03) with { HydrolysisRate = estroneTransit },
            EstradiolRoute(Oyama, "EV", Oral, .05, .03),
            EstradiolRoute(Oyama, "E2", TransdermalGel, .0193, .05),
            EstradiolRoute(OyamaPatch, "E2", TransdermalPatch, .0075, 1),
            SublingualRoute(Oyama, "E2", .11, .32, fastElimination: 1.2) with { SlowTransitRate = estroneTransit },
            SublingualRoute(Oyama, "EV", .11, .05, hydrolysis: .07),
            Route("T", EstimationTarget.Testosterone, TransdermalGel, .05, .5, .1, source: Oyama, litersPerKg: 1)
                with { BrandName = "AndroGel", StrengthMg = 10m, StrengthUnit = MedicationDoseUnit.Gram },
            Route("T", EstimationTarget.Testosterone, TransdermalPatch, .03, .5, 1, source: OyamaPatch, litersPerKg: 1),
        ];
    }

    private static RouteParameters OyamaSubcutaneous(RouteParameters intramuscular) => intramuscular with
    {
        Route = SubcutaneousInjection,
        FastRate = intramuscular.FastRate * .5,
        SlowRate = intramuscular.SlowRate * .5,
        Source = "Oyama: src/domain/constants.ts and transmasc/t-sc.ts",
    };

    private static RouteParameters EstradiolRoute(string source, string code, RouteOfAdministration route,
        double absorption, double exposure) => Route(code, EstimationTarget.Estradiol, route, absorption, .41, exposure, source: source);

    private static RouteParameters SublingualRoute(string source, string code, double theta, double swallowedRate,
        double hydrolysis = 0, double? fastElimination = null, double recycling = 0) =>
        new(code, EstimationTarget.Estradiol, Sublingual, theta, 1.8, swallowedRate, hydrolysis, .41, 1, .03, 0, 2, source)
        {
            FastEliminationRate = fastElimination,
            SwallowedRecyclingExposure = recycling,
        };

    private static ImmutableArray<LayeredGelParameters> NamedGels(string source) =>
    [
        new("Oestrogel", .6m, 750, 1.5, .140, 1.260, .022, source),
        new("EstroGel", .6m, 750, 1.5, .140, 1.260, .022, source),
        new("Estreva", 1m, 400, 1.5, .154, 1.246, .022, source),
        new("Divigel", 1m, 200, 1, .168, 1.232, .024, source),
    ];
}
