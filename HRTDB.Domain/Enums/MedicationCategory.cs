namespace HRTDB.Domain.Enums;

/// <summary>
/// Pharmacological category of a medication used in HRT.
/// </summary>
public enum MedicationCategory
{
    /// <summary>Estrogens (e.g., estradiol valerate, estradiol benzoate, EEn).</summary>
    Estrogen,

    /// <summary>Progestogens (e.g., progesterone, medroxyprogesterone acetate).</summary>
    Progestogen,

    /// <summary>Antiandrogens (e.g., cyproterone acetate, spironolactone, bicalutamide).</summary>
    Antiandrogen,

    FiveAlphaReductaseInhibitor,

    /// <summary>Selective estrogen receptor modulators (e.g., raloxifene, tamoxifen).</summary>
    Serm,

    GnrhAgonist,

    GnrhAntagonist,

    /// <summary>GnRH therapy recorded without a known mechanism.</summary>
    UnspecifiedGnrhTherapy,

    /// <summary>Androgens (e.g., testosterone, DHEA — primarily for masculinizing HRT).</summary>
    Androgen,

    /// <summary>Any other medication not covered above.</summary>
    Other
}
