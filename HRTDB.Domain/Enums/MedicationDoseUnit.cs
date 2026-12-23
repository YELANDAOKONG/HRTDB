namespace HRTDB.Domain.Enums;

/// <summary>
/// Unit used to express a single administered dose of medication.
/// </summary>
public enum MedicationDoseUnit
{
    /// <summary>Milligrams (mg).</summary>
    Mg,

    /// <summary>Millilitres (mL) — common for injectable solutions.</summary>
    Ml,

    /// <summary>Micrograms (mcg / μg).</summary>
    Mcg,

    /// <summary>Number of transdermal patches applied.</summary>
    Patch,

    /// <summary>Number of drops (e.g., oral or topical drops).</summary>
    Drops,

    /// <summary>Number of pump actuations (e.g., gel pumps).</summary>
    Pumps,

    /// <summary>Grams (g) — common for transdermal gels measured by weight.</summary>
    Gram,

    /// <summary>Individual sachets or packets.</summary>
    Sachet,
    Tablet,
    Capsule,
    Spray,
    Implant,
    InternationalUnit,
    /// <summary>One labeled vial of medication, before reconstitution where applicable.</summary>
    Vial,
    /// <summary>One labeled prefilled syringe.</summary>
    Syringe
}
