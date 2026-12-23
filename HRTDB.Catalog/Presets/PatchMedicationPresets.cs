using System.Collections.Immutable;

using static HRTDB.Catalog.Presets.MedicationPresetFactory;

namespace HRTDB.Catalog.Presets;

internal static class PatchMedicationPresets
{
    private const string EstramonLabel = "https://hexal-de.cms.sandoz.com/sites/default/files/pim_assets/hexal_smpc_2579240_doc_de-de.pdf";
    private const string EstranaLabel = "https://www.pmda.go.jp/PmdaSearch/iyakuDetail/ResultDataSetPDF/650034_2473700S2076_1_23";
    private static readonly ImmutableArray<string> _estramonAliases = ["德国雌二醇贴片", "德國雌二醇貼片"];
    private static readonly ImmutableArray<string> _estranaAliases = ["久光", "日本雌二醇贴片", "日本雌二醇貼片", "エストラーナテープ"];

    internal static ImmutableArray<MedicationPreset> Entries { get; } =
    [
        Patch("climara-50-mcg-per-day", "Climara", contentMg: 3.8m, releaseMcgPerDay: 50m,
            "US", DailyMed("1e9702c4-f2d7-4ea8-b6e8-7dca31671864"), ["Progynova TS", "雌二醇贴片"]),
        Patch("estramon-25-mcg-per-day", "Estramon", contentMg: 2m, releaseMcgPerDay: 25m,
            "DE", EstramonLabel, _estramonAliases),
        Patch("estramon-37-5-mcg-per-day", "Estramon", contentMg: 3m, releaseMcgPerDay: 37.5m,
            "DE", "https://hexal-de.cms.sandoz.com/sites/default/files/pim_assets/hexal_smpc_2579244_doc_de-de.pdf", _estramonAliases),
        Patch("estramon-50-mcg-per-day", "Estramon", contentMg: 4m, releaseMcgPerDay: 50m,
            "DE", EstramonLabel, _estramonAliases),
        Patch("estramon-75-mcg-per-day", "Estramon", contentMg: 6m, releaseMcgPerDay: 75m,
            "DE", "https://products-sandoz-biz.cms.sandoz.com/sites/default/files/pim_assets/hexal_smpc_3546174_doc_de-de.pdf", _estramonAliases),
        Patch("estramon-100-mcg-per-day", "Estramon", contentMg: 8m, releaseMcgPerDay: 100m,
            "DE", EstramonLabel, _estramonAliases),
        Patch("estrana-0-09-mg", "Estrana Tapes", contentMg: 0.09m, releaseMcgPerDay: null,
            "JP", EstranaLabel, _estranaAliases),
        Patch("estrana-0-18-mg", "Estrana Tapes", contentMg: 0.18m, releaseMcgPerDay: null,
            "JP", EstranaLabel, _estranaAliases),
        Patch("estrana-0-36-mg", "Estrana Tapes", contentMg: 0.36m, releaseMcgPerDay: null,
            "JP", EstranaLabel, _estranaAliases),
        Patch("estrana-0-72-mg", "Estrana Tapes", contentMg: 0.72m, releaseMcgPerDay: null,
            "JP", EstranaLabel, _estranaAliases),
        .. PatchSeries("climara", "Climara", "US", DailyMed("1e9702c4-f2d7-4ea8-b6e8-7dca31671864"),
            [(25m, 2m), (37.5m, 2.85m), (60m, 4.55m), (75m, 5.7m)]),
        Patch("climara-100-mcg-per-day", "Climara", contentMg: 7.6m, releaseMcgPerDay: 100m,
            "US", DailyMed("1e9702c4-f2d7-4ea8-b6e8-7dca31671864"), ["Progynova TS", "雌二醇贴片"]),
        .. PatchSeries("estraderm", "Estraderm", "US", "https://www.accessdata.fda.gov/drugsatfda_docs/label/2017/019081s043lbl.pdf",
            [(50m, 4m), (100m, 8m)]),
        .. PatchSeries("estraderm-mx", "Estraderm MX", "GB", "https://www.medicines.org.uk/emc/files/pil.5838.pdf",
            [(25m, 0.75m), (50m, 1.5m), (75m, 2.25m), (100m, 3m)]),
        .. PatchSeries("estradot", "Estradot", "IE", "https://assets.hpra.ie/products/Human/22611/e3dadfc9-2df8-44c1-9f91-df6d5ece5940.pdf",
            [(25m, 0.39m), (37.5m, 0.585m), (50m, 0.78m), (75m, 1.17m), (100m, 1.56m)]),
        .. PatchSeries("evorel", "Evorel", "GB", "https://www.medicines.org.uk/emc/medicine/44641/spc",
            [(25m, 1.55m), (50m, 3.10m), (75m, 4.65m), (100m, 6.20m)])
    ];

    private static IEnumerable<MedicationPreset> PatchSeries(string codePrefix, string brand, string market,
        string label, (decimal ReleaseMcgPerDay, decimal ContentMg)[] strengths) =>
        strengths.Select(strength => Patch(
            FormattableString.Invariant($"{codePrefix}-{strength.ReleaseMcgPerDay}-mcg-per-day").Replace('.', '-'),
            brand, strength.ContentMg, strength.ReleaseMcgPerDay, market, label, ["雌二醇贴片", "雌二醇貼片"]));
}
