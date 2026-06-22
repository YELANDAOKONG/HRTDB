namespace HRTDB.Domain.Enums;

/// <summary>
/// Unit of measurement for a laboratory result value.
/// Raw values are always stored alongside their original unit.
/// </summary>
public enum LabUnit
{
    // ── Mass concentration ───────────────────────────────────────────────────

    /// <summary>Nanograms per millilitre (ng/mL). Common for testosterone, prolactin.</summary>
    NgPerMl,

    /// <summary>Picograms per millilitre (pg/mL). Common for estradiol (non-SI).</summary>
    PgPerMl,

    /// <summary>Nanograms per decilitre (ng/dL). Common for testosterone in US labs.</summary>
    NgPerDl,

    /// <summary>Micrograms per decilitre (μg/dL). Common for DHEA-S.</summary>
    UgPerDl,

    /// <summary>Nanograms per litre (ng/L).</summary>
    NgPerL,

    // ── Molar concentration ──────────────────────────────────────────────────

    /// <summary>Nanomoles per litre (nmol/L). Common for testosterone, SHBG (SI).</summary>
    NmolPerL,

    /// <summary>Picomoles per litre (pmol/L). Common for estradiol (SI).</summary>
    PmolPerL,

    /// <summary>Millimoles per litre (mmol/L). Common for blood glucose, lipids.</summary>
    MmolPerL,

    // ── International / arbitrary units ─────────────────────────────────────

    /// <summary>Milli-international units per millilitre (mIU/mL). Common for FSH, LH, TSH.</summary>
    MiuPerMl,

    /// <summary>International units per litre (IU/L). Used by some labs for FSH/LH.</summary>
    IuPerL,

    /// <summary>Milli-international units per litre (mIU/L). Used for prolactin (WHO standard).</summary>
    MiuPerL,

    // ── Mass per volume (haematology) ────────────────────────────────────────

    /// <summary>Grams per litre (g/L). Used for haemoglobin in SI regions.</summary>
    GPerL,

    /// <summary>Grams per decilitre (g/dL). Used for haemoglobin in US labs.</summary>
    GPerDl,

    /// <summary>Milligrams per decilitre (mg/dL). Common for blood glucose, cholesterol (US).</summary>
    MgPerDl,

    // ── Count / ratio ────────────────────────────────────────────────────────

    /// <summary>Cells per microlitre (cells/μL). Common for RBC, WBC, platelet counts.</summary>
    NumberPerMicroL,

    /// <summary>Percentage (%). Used for haematocrit (HCT), body fat, etc.</summary>
    Percentage,

    // ── Enzyme activity ──────────────────────────────────────────────────────

    /// <summary>Units per litre (U/L). Used for liver enzymes (ALT, AST, ALP).</summary>
    UPerL
}
