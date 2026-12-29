using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Defines a medication (pharmaceutical or compounded/DIY) that can be referenced
/// in <see cref="MedicationLog"/> entries.
/// </summary>
public class Medication : TrackedRecord
{
    public Guid ProfileId { get; init; }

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

    /// <summary>Optional product identifier printed on the label, not the internal record ID or batch number.</summary>
    public string? ProductCode { get; set; }

    /// <summary>Stable substance identifier, independent of the product name.</summary>
    public string? SubstanceCode { get; set; }
    public string? DosageForm { get; set; }

    public decimal? PatchReleaseMcgPerDay { get; set; }

    /// <summary>Pharmacological category of this medication.</summary>
    public MedicationCategory Category { get; set; }

    /// <summary>Routes of administration typically used with this medication.</summary>
    public List<RouteOfAdministration> CommonRoutes { get; set; } = [];

    public bool IsCompounded { get; set; }

    /// <summary>Optional formulation and package details for any product.</summary>
    public CompoundInfo? CompoundInfo { get; set => field = value?.Copy(); }

    /// <summary>Optional free-text notes (e.g., sourcing, storage conditions).</summary>
    public string? Notes { get; set; }
}
