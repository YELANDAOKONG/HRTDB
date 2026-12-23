using System.Collections.Immutable;

using static HRTDB.Catalog.Presets.MedicationPresetFactory;

namespace HRTDB.Catalog.Presets;

internal static class GelMedicationPresets
{
    private const string OestrogelLabel = "https://www.medicines.org.uk/emc/files/pil.353.pdf";
    private const string SandrenaLabel = "https://www.medsafe.govt.nz/Profs/datasheet/s/SandrenaGel.pdf";

    internal static ImmutableArray<MedicationPreset> Entries { get; } =
    [
        Gel("oestrogel-pump-0-06-percent", "E2", "Oestrogel", 0.06m, "GB", OestrogelLabel,
            ["爱斯妥", "愛斯妥", "雌二醇凝胶"], gramsPerPump: 1.25m, containerWeightGrams: 80m),
        Gel("oestrogel-tube-0-06-percent-30-g", "E2", "Oestrogel", 0.06m,
            "CN", "https://tfsci.mtf.wiki/zh-cn/misc/oestrogel/",
            ["爱斯妥", "愛斯妥", "雌二醇凝胶"], containerWeightGrams: 30m),
        Gel("jianmin-gel-0-06-percent-40-g", "E2", "Jianmin", 0.06m,
            "CN", "https://mtf.wiki/hugo-static/images/medicine/gel/jianmin_gel_instructions.jpg",
            ["健民", "雌二醇凝胶"], containerWeightGrams: 40m),
        Gel("androgel-pump-1-62-percent", "T", "AndroGel", 1.62m, "US",
            DailyMed("f4e8d29b-8707-4d47-e053-2a95a90aecee"), ["睾酮凝胶"], gramsPerPump: 1.25m),
        Gel("androgel-sachet-40-5-mg", "T", "AndroGel", 1.62m, "US",
            DailyMed("f4e8d29b-8707-4d47-e053-2a95a90aecee"), ["睾酮凝胶"], gramsPerSachet: 2.5m),
        Gel("oestrogel-tube-0-06-percent-80-g", "E2", "Oestrogel", 0.06m,
            "CN", "https://tfsci.mtf.wiki/zh-cn/misc/oestrogel/", ["爱斯妥", "愛斯妥", "雌二醇凝胶"], containerWeightGrams: 80m),
        Gel("estrogel-pump-0-06-percent-50-g", "E2", "EstroGel", 0.06m,
            "US", "https://www.accessdata.fda.gov/drugsatfda_docs/label/2023/021166s018lbl.pdf", ["雌二醇凝胶"],
            gramsPerPump: 1.25m, containerWeightGrams: 50m),
        Gel("gynokadin-pump-0-06-percent", "E2", "Gynokadin", 0.06m,
            "DE", "https://www.fachinfo.de/fi/pdf/001638/gynokadin-r-dosiergel", ["雌二醇凝胶"],
            gramsPerPump: 1.25m, containerWeightGrams: 80m),
        Gel("oestraclin-tube-0-06-percent", "E2", "Oestraclin", 0.06m,
            "ES", "https://cima.aemps.es/cima/dochtml/p/59577/Prospecto_59577.html", ["雌二醇凝胶"], containerWeightGrams: 80m),
        Gel("estrogel-pump-0-06-percent-80-g", "E2", "Estrogel", 0.06m,
            "CA", "https://pdf.hres.ca/dpd_pm/00072270.PDF", ["Organon Estrogel", "雌二醇凝胶"],
            gramsPerPump: 1.25m, containerWeightGrams: 80m),
        Gel("estreva-pump-0-1-percent", "E2", "Estreva", 0.1m,
            "FR", "https://base-donnees-publique.medicaments.gouv.fr/medicament/63216075/extrait", ["雌二醇凝胶"],
            gramsPerPump: 0.5m, containerWeightGrams: 50m),
        Gel("sandrena-sachet-0-5-mg", "E2", "Sandrena", 0.1m, "NZ", SandrenaLabel, ["雌二醇凝胶"], gramsPerSachet: 0.5m),
        Gel("sandrena-sachet-1-mg", "E2", "Sandrena", 0.1m, "NZ", SandrenaLabel, ["雌二醇凝胶"], gramsPerSachet: 1m)
    ];
}
