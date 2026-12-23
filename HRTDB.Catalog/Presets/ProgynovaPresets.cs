using System.Collections.Immutable;

using static HRTDB.Catalog.Presets.MedicationPresetFactory;
using static HRTDB.Domain.Enums.MedicationDoseUnit;

namespace HRTDB.Catalog.Presets;

internal static class ProgynovaPresets
{
    internal static ImmutableArray<MedicationPreset> Entries { get; } =
    [
        OralSolid("progynova-1-mg", "EV", "Progynova", Tablet, 1m,
            "GB", "https://www.medicines.org.uk/emc/product/1415/smpc", ["补佳乐", "補佳樂", "戊酸雌二醇"]),
        OralSolid("progynova-2-mg", "EV", "Progynova", Tablet, 2m,
            "GB", "https://www.medicines.org.uk/emc/product/1417/smpc", ["补佳乐", "補佳樂", "戊酸雌二醇"]),
        OralSolid("progynova-cn-1-mg", "EV", "Progynova (mainland China pack)", Tablet, 1m,
            "CN", "https://tfsci.mtf.wiki/zh-cn/misc/progynova/",
            ["补佳乐", "補佳樂", "国补", "國補", "戊酸雌二醇"], packageNotes: "21 tablets per box."),
        OralSolid("progynova-de-1-mg", "EV", "Progynova 21 mite (German pack)", Tablet, 1m,
            "DE", "https://www.fachinfo.de/fi/pdf/026066/progynova-21-mite",
            ["补佳乐", "補佳樂", "德补", "德補", "戊酸雌二醇"], packageNotes: "One or three calendar packs of 21 tablets."),
        OralSolid("progynova-de-2-mg", "EV", "Progynova 21 (German pack)", Tablet, 2m,
            "DE", "https://www.fachinfo.de/fi/pdf/026067/progynova-21",
            ["补佳乐", "補佳樂", "德补", "德補", "戊酸雌二醇"], packageNotes: "One or three calendar packs of 21 tablets."),
        OralSolid("progynova-th-2-mg", "EV", "Progynova (Thai pack)", Tablet, 2m,
            "TH", "https://pertento.fda.moph.go.th/FDA_SEARCH_DRUG/SEARCH_DRUG/pop-up_drug_ex.aspx?Newcode=U1DR1C1022640003811C",
            ["补佳乐", "補佳樂", "泰补", "泰補", "戊酸雌二醇"], packageNotes: "Three blisters of 28 tablets per box.")
    ];
}
