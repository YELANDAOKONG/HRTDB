using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>Creates independent marker definitions with stable IDs across databases.</summary>
public static class BuiltInLabMarkers
{
    public static IReadOnlyList<LabMarker> Create() =>
    [
        Marker(1, "E2", "Estradiol", LabUnit.PgPerMl, LabMarkerCategory.SexHormones),
        Marker(2, "T", "Total testosterone", LabUnit.NgPerDl, LabMarkerCategory.SexHormones),
        Marker(3, "FT", "Free testosterone", LabUnit.PgPerMl, LabMarkerCategory.SexHormones),
        Marker(4, "SHBG", "Sex hormone-binding globulin", LabUnit.NmolPerL, LabMarkerCategory.SexHormones),
        Marker(5, "P4", "Progesterone", LabUnit.NgPerMl, LabMarkerCategory.SexHormones),
        Marker(6, "LH", "Luteinizing hormone", LabUnit.IuPerL, LabMarkerCategory.Gonadotropins),
        Marker(7, "FSH", "Follicle-stimulating hormone", LabUnit.IuPerL, LabMarkerCategory.Gonadotropins),
        Marker(8, "PRL", "Prolactin", LabUnit.NgPerMl, LabMarkerCategory.PituitaryHormones),
        Marker(9, "TSH", "Thyroid-stimulating hormone", LabUnit.MiuPerL, LabMarkerCategory.Thyroid),
        Marker(10, "HCT", "Hematocrit", LabUnit.Percentage, LabMarkerCategory.BloodCount),
        Marker(11, "HGB", "Hemoglobin", LabUnit.GPerL, LabMarkerCategory.BloodCount),
        Marker(12, "ALT", "Alanine aminotransferase", LabUnit.UPerL, LabMarkerCategory.LiverFunction),
        Marker(13, "AST", "Aspartate aminotransferase", LabUnit.UPerL, LabMarkerCategory.LiverFunction),
        Marker(14, "K", "Potassium", LabUnit.MmolPerL, LabMarkerCategory.Other),
        Marker(15, "CREA", "Creatinine", LabUnit.MgPerDl, LabMarkerCategory.KidneyFunction),
        Marker(16, "LDL-C", "LDL cholesterol", LabUnit.MmolPerL, LabMarkerCategory.Lipids),
        Marker(17, "HDL-C", "HDL cholesterol", LabUnit.MmolPerL, LabMarkerCategory.Lipids),
        Marker(18, "TG", "Triglycerides", LabUnit.MmolPerL, LabMarkerCategory.Lipids),
        Marker(19, "GLU", "Glucose", LabUnit.MmolPerL, LabMarkerCategory.GlucoseMetabolism),
        Marker(20, "E1", "Estrone", LabUnit.PgPerMl, LabMarkerCategory.SexHormones),
        Marker(21, "UE3", "Unconjugated estriol", LabUnit.NgPerMl, LabMarkerCategory.SexHormones),
        Marker(22, "DHT", "Dihydrotestosterone", LabUnit.NgPerDl, LabMarkerCategory.SexHormones),
        Marker(23, "DHEA-S", "Dehydroepiandrosterone sulfate", LabUnit.UgPerDl, LabMarkerCategory.SexHormones),
        Marker(24, "ALB", "Albumin", LabUnit.GPerL, LabMarkerCategory.LiverFunction),
        Marker(25, "GGT", "Gamma-glutamyl transferase", LabUnit.UPerL, LabMarkerCategory.LiverFunction),
        Marker(26, "TC", "Total cholesterol", LabUnit.MmolPerL, LabMarkerCategory.Lipids),
        Marker(27, "HbA1c", "Glycated hemoglobin", LabUnit.Percentage, LabMarkerCategory.GlucoseMetabolism),
        Marker(28, "PLT", "Platelet count", LabUnit.NumberPerMicroL, LabMarkerCategory.BloodCount),
        Marker(29, "WBC", "White blood cell count", LabUnit.NumberPerMicroL, LabMarkerCategory.BloodCount)
    ];

    private static LabMarker Marker(int id, string code, string name, LabUnit unit, LabMarkerCategory category)
        => new()
        {
            Id = new Guid(id, 0x4952, 0x4c42, 0x80, 0, 0, 0, 0, 0, 0, 1),
            Code = code,
            DisplayName = name,
            DefaultUnit = unit,
            Category = category,
            IsBuiltIn = true
        };
}
