namespace HRTDB.Domain.Models;

/// <summary>
/// Describes the formulation details of a compounded or DIY medication.
/// Only used when <see cref="Medication.IsCompounded"/> is <c>true</c>.
/// </summary>
public class CompoundInfo
{
    /// <summary>
    /// Carrier vehicle or base used in the preparation.
    /// Examples: "Benzyl Benzoate / Castor Oil (BB/CO 20:80)",
    ///           "MCT Oil", "Ethanol gel base".
    /// </summary>
    public string? VehicleOrBase { get; set; }

    /// <summary>Active ingredients and their concentrations in this preparation.</summary>
    public List<ActiveIngredient> Ingredients { get; set; } = [];

    /// <summary>
    /// Batch identifier or sourcing note (e.g., brew date, supplier reference).
    /// Useful for tracking across different home-brew batches.
    /// </summary>
    public string? BatchInfo { get; set; }

    /// <summary>Optional additional notes about the compound.</summary>
    public string? Notes { get; set; }
}
