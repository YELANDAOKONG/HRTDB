using System.Collections.Immutable;

using HRTDB.Domain.Enums;
using static HRTDB.Catalog.Presets.MedicationPresetFactory;
using static HRTDB.Domain.Enums.MedicationDoseUnit;
using static HRTDB.Domain.Enums.RouteOfAdministration;

namespace HRTDB.Catalog.Presets;

internal static class ParenteralMedicationPresets
{
    private const string PelaninLabel = "https://mtf.wiki/hugo-static/documents/pelanin.pdf";
    private const string TrelstarLabel = "https://www.accessdata.fda.gov/drugsatfda_docs/label/2026/021288s047lbl.pdf";
    private const string LupronLabel = "https://www.abbvie.ca/content/dam/abbvie-dotcom/ca/en/documents/products/LUPRON_DEPOT_PM_EN.pdf";

    internal static ImmutableArray<MedicationPreset> Entries { get; } =
    [
        Injection("progynon-depot-10-mg-per-ml", "EV", "Progynon-Depot", 10m, IntramuscularInjection,
            "JP", "https://www.info.pmda.go.jp/go/interview/1/670109_2473402A2059_1_006_1F.pdf",
            ["日雌", "戊酸雌二醇"], containerVolumeMl: 1m),
        Injection("delestrogen-10-mg-per-ml", "EV", "Delestrogen", 10m, IntramuscularInjection,
            "US", DailyMed("e8f94df9-0692-4462-a7f0-fe019a0a3f07"), ["戊酸雌二醇"], containerVolumeMl: 5m),
        Injection("delestrogen-20-mg-per-ml", "EV", "Delestrogen", 20m, IntramuscularInjection,
            "US", DailyMed("e8f94df9-0692-4462-a7f0-fe019a0a3f07"), ["戊酸雌二醇"], containerVolumeMl: 5m),
        Injection("delestrogen-40-mg-per-ml", "EV", "Delestrogen", 40m, IntramuscularInjection,
            "US", DailyMed("e8f94df9-0692-4462-a7f0-fe019a0a3f07"), ["戊酸雌二醇"], containerVolumeMl: 5m),
        Injection("depo-estradiol-5-mg-per-ml", "EC", "Depo-Estradiol", 5m, IntramuscularInjection,
            "US", DailyMed("9a4229fd-fecd-4ac1-9c4f-6d442533457f"), ["环戊丙酸雌二醇"], containerVolumeMl: 5m),
        Create("zoladex-3-6-mg", "GOS", "Zoladex", "Implant", RouteOfAdministration.Implant,
            MedicationDoseUnit.Implant, 3.6m, "US",
            "https://www.accessdata.fda.gov/drugsatfda_docs/label/2026/019726s076lbl020515s013lbl.pdf",
            ["诺雷得", "戈舍瑞林", "GnRH"]),
        Injection("depo-testosterone-100-mg-per-ml", "TC", "Depo-Testosterone", 100m, IntramuscularInjection,
            "US", DailyMed("cfbb53d4-b868-4a28-8436-f9112eb01c39"), ["环戊丙酸睾酮"], containerVolumeMl: 10m),
        Injection("depo-testosterone-200-mg-per-ml", "TC", "Depo-Testosterone", 200m, IntramuscularInjection,
            "US", DailyMed("cfbb53d4-b868-4a28-8436-f9112eb01c39"), ["环戊丙酸睾酮"]),
        Injection("xyosted-50-mg-per-0-5-ml", "TE", "Xyosted", 100m, SubcutaneousInjection,
            "US", DailyMed("8a3d204c-be26-49e0-8599-0ac12a272e81"), ["庚酸睾酮"], containerVolumeMl: 0.5m),
        Injection("nebido-1000-mg-per-4-ml", "TU", "Nebido", 250m, IntramuscularInjection,
            "GB", "https://www.medicines.org.uk/emc/product/14631/smpc", ["十一酸睾酮"], containerVolumeMl: 4m),
        Injection("pelanin-depot-5-mg-per-ml", "EV", "Pelanin Depot", 5m, IntramuscularInjection,
            "JP", PelaninLabel, ["持田日雌", "戊酸雌二醇"], containerVolumeMl: 1m),
        Injection("pelanin-depot-10-mg-per-ml", "EV", "Pelanin Depot", 10m, IntramuscularInjection,
            "JP", PelaninLabel, ["持田日雌", "戊酸雌二醇"], containerVolumeMl: 1m),
        Injection("american-regent-ev-20-mg-per-ml", "EV", "American Regent estradiol valerate", 20m, IntramuscularInjection,
            "US", "https://mtf.wiki/hugo-static/documents/generic-ev.pdf", ["戊酸雌二醇"], containerVolumeMl: 5m),
        Injection("american-regent-ev-40-mg-per-ml", "EV", "American Regent estradiol valerate", 40m, IntramuscularInjection,
            "US", "https://mtf.wiki/hugo-static/documents/generic-ev.pdf", ["戊酸雌二醇"], containerVolumeMl: 5m),
        Injection("estraproval-depot-10-mg-per-ml", "EV", "Estraproval Depot", 10m, IntramuscularInjection,
            "IN", "https://tfsci.mtf.wiki/zh-cn/misc/estraproval-depot/", ["印雌", "戊酸雌二醇"], containerVolumeMl: 1m),
        Injection("estradiol-benzoate-2-mg-per-ml", "EB", "Estradiol benzoate injection", 2m, IntramuscularInjection,
            "CN", "https://www.dayi.org.cn/drug/1143814", ["苯甲酸雌二醇"], containerVolumeMl: 1m),
        Create("medroxyprogesterone-150-mg-per-ml", "MPA", "Medroxyprogesterone acetate", "Injection suspension",
            IntramuscularInjection, Ml, 150m, "US", DailyMed("fda1aa8a-5739-482a-b4f6-9741ef4d9977"), ["醋酸甲羟孕酮"]),
        Create("trelstar-3-75-mg", "TRIP", "Trelstar", "Powder for injection suspension", IntramuscularInjection,
            Vial, 3.75m, "US", TrelstarLabel, ["曲普瑞林", "帕莫酸曲普瑞林", "GnRH"]),
        Create("trelstar-11-25-mg", "TRIP", "Trelstar", "Powder for injection suspension", IntramuscularInjection,
            Vial, 11.25m, "US", TrelstarLabel, ["曲普瑞林", "帕莫酸曲普瑞林", "GnRH"]),
        Create("trelstar-22-5-mg", "TRIP", "Trelstar", "Powder for injection suspension", IntramuscularInjection,
            Vial, 22.5m, "US", TrelstarLabel, ["曲普瑞林", "帕莫酸曲普瑞林", "GnRH"]),
        Create("lupron-depot-3-75-mg", "LEUP", "Lupron Depot", "Powder for injection suspension",
            IntramuscularInjection, Syringe, 3.75m, "CA", LupronLabel, ["亮丙瑞林", "醋酸亮丙瑞林", "GnRH"]),
        Create("lupron-depot-11-25-mg", "LEUP", "Lupron Depot", "Powder for injection suspension",
            IntramuscularInjection, Syringe, 11.25m, "CA", LupronLabel, ["亮丙瑞林", "醋酸亮丙瑞林", "GnRH"]),
        Create("leuplin-3-75-mg", "LEUP", "Leuplin", "Powder for injection suspension",
            SubcutaneousInjection, Vial, 3.75m, "JP",
            "https://www.pmda.go.jp/PmdaSearch/iyakuDetail/ResultDataSetPDF/400256_2499407D1031_1_08",
            ["亮丙瑞林", "醋酸亮丙瑞林", "GnRH"]),
        Create("zoladex-10-8-mg", "GOS", "Zoladex", "Implant", RouteOfAdministration.Implant,
            MedicationDoseUnit.Implant, 10.8m, "DE", "https://www.fachinfo.de/fi/pdf/007801", ["诺雷得", "戈舍瑞林", "GnRH"])
    ];
}
