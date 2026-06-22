namespace HRTDB.Domain.Enums;

/// <summary>
/// Unit of measurement for a laboratory result value.
/// Raw values are always stored alongside their original unit.
/// </summary>
public enum LabUnit
{
    // ── Mass concentration ───────────────────────────────────────────────────

    /// <summary>Micrograms per millilitre (μg/mL).</summary>
    UgPerMl,

    /// <summary>Micrograms per decilitre (μg/dL). Common for DHEA-S.</summary>
    UgPerDl,

    /// <summary>Micrograms per litre (μg/L).</summary>
    UgPerL,

    /// <summary>Nanograms per millilitre (ng/mL). Common for testosterone, prolactin.</summary>
    NgPerMl,

    /// <summary>Nanograms per decilitre (ng/dL). Common for testosterone in US labs.</summary>
    NgPerDl,

    /// <summary>Nanograms per litre (ng/L).</summary>
    NgPerL,

    /// <summary>Picograms per millilitre (pg/mL). Common for estradiol (non-SI).</summary>
    PgPerMl,

    /// <summary>Picograms per decilitre (pg/dL).</summary>
    PgPerDl,

    /// <summary>Picograms per litre (pg/L).</summary>
    PgPerL,

    // ── Molar concentration ──────────────────────────────────────────────────

    /// <summary>Nanomoles per millilitre (nmol/mL).</summary>
    NmolPerMl,

    /// <summary>Nanomoles per decilitre (nmol/dL).</summary>
    NmolPerDl,

    /// <summary>Nanomoles per litre (nmol/L). Common for testosterone, SHBG (SI).</summary>
    NmolPerL,

    /// <summary>Picomoles per decilitre (pmol/dL).</summary>
    PmolPerDl,

    /// <summary>Picomoles per litre (pmol/L). Common for estradiol (SI).</summary>
    PmolPerL,

    /// <summary>Millimoles per litre (mmol/L). Common for blood glucose, lipids.</summary>
    MmolPerL,

    // ── International / arbitrary units ─────────────────────────────────────

    /// <summary>International units per millilitre (IU/mL).</summary>
    IuPerMl,

    /// <summary>Milli-international units per millilitre (mIU/mL). Common for FSH, LH, TSH.</summary>
    MiuPerMl,

    /// <summary>Micro-international units per millilitre (μIU/mL). Equivalent to mIU/L.</summary>
    MicroIuPerMl,

    /// <summary>International units per litre (IU/L). Used by some labs for FSH/LH.</summary>
    IuPerL,

    /// <summary>Milli-international units per litre (mIU/L). Used for prolactin (WHO standard).</summary>
    MiuPerL,

    // ── Equivalents ──────────────────────────────────────────────────────────

    /// <summary>Milliequivalents per litre (mEq/L). Standard for electrolytes like Potassium.</summary>
    MEqPerL,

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
