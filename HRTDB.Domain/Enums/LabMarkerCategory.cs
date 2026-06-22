namespace HRTDB.Domain.Enums;

/// <summary>
/// Broad category of a laboratory marker.
/// </summary>
public enum LabMarkerCategory
{
    /// <summary>Sex hormones (E2, E1, T, DHT, progesterone, DHEA-S, SHBG, etc.).</summary>
    SexHormones,

    /// <summary>Gonadotropins (FSH, LH).</summary>
    Gonadotropins,

    /// <summary>Pituitary hormones (prolactin, GH, ACTH, etc.).</summary>
    PituitaryHormones,

    /// <summary>Thyroid markers (TSH, FT3, FT4, T3, T4).</summary>
    Thyroid,

    /// <summary>Complete blood count markers (RBC, WBC, haemoglobin, haematocrit, platelets).</summary>
    BloodCount,

    /// <summary>Liver function tests (ALT, AST, ALP, GGT, bilirubin, albumin).</summary>
    LiverFunction,

    /// <summary>Kidney function markers (creatinine, urea, eGFR, uric acid).</summary>
    KidneyFunction,

    /// <summary>Lipid panel (total cholesterol, LDL, HDL, triglycerides).</summary>
    Lipids,

    /// <summary>Blood glucose and insulin markers (fasting glucose, HbA1c, insulin).</summary>
    GlucoseMetabolism,

    /// <summary>Any marker not covered by the categories above.</summary>
    Other
}
