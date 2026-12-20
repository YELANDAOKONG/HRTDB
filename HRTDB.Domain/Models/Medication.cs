using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Defines a medication (pharmaceutical or compounded/DIY) that can be referenced
/// in <see cref="MedicationLog"/> entries.
/// </summary>
public class Medication
{
    /// <summary>Unique identifier for this medication definition.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// International non-proprietary name (INN) or generic substance name.
    /// Example: "Estradiol Valerate", "Testosterone Cypionate".
    /// </summary>
    public string GenericName { get; set; } = string.Empty;

    /// <summary>
    /// Brand / trade name, if applicable.
    /// Example: "Progynova", "Androgel".
    /// <c>null</c> for unnamed compounded preparations.
    /// </summary>
    public string? BrandName { get; set; }

    /// <summary>Stable substance identifier, independent of the product name.</summary>
    public string? SubstanceCode { get; set; }
    public string? DosageForm { get; set; }

    /// <summary>Compound mass per one unit of the preparation, e.g. mg per tablet or mL.</summary>
    public decimal? StrengthMg { get; set; }
    public MedicationDoseUnit? StrengthPerUnit { get; set; }
    public decimal? PatchReleaseMcgPerDay { get; set; }

    /// <summary>Pharmacological category of this medication.</summary>
    public MedicationCategory Category { get; set; }

    /// <summary>Routes of administration typically used with this medication.</summary>
    public List<RouteOfAdministration> CommonRoutes { get; set; } = [];

    /// <summary>
    /// Indicates this is a compounded, DIY, or community-sourced preparation
    /// rather than a commercially manufactured product.
    /// When <c>true</c>, <see cref="CompoundInfo"/> should be populated.
    /// </summary>
    public bool IsCompounded { get; set; }

    /// <summary>
    /// Detailed formulation information for compounded / DIY preparations.
    /// <c>null</c> when <see cref="IsCompounded"/> is <c>false</c>.
    /// </summary>
    public CompoundInfo? CompoundInfo { get; set; }

    /// <summary>Optional free-text notes (e.g., sourcing, storage conditions).</summary>
    public string? Notes { get; set; }
}
