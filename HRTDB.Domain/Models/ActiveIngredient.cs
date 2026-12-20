namespace HRTDB.Domain.Models;

/// <summary>
/// Represents a single active pharmaceutical ingredient (API) within a
/// compounded preparation, including its concentration per unit volume or dose.
/// </summary>
public class ActiveIngredient
{
    public string? SubstanceCode { get; set; }

    /// <summary>
    /// Name of the active substance.
    /// Examples: "Estradiol Benzoate", "Testosterone Enanthate", "Progesterone".
    /// </summary>
    public string SubstanceName { get; set; } = string.Empty;

    /// <summary>
    /// Amount of the substance per unit of preparation
    /// (e.g., per mL for injectable solutions, per gram for gels).
    /// </summary>
    public decimal AmountPerUnit { get; set; }

    /// <summary>
    /// Concentration unit expressed as a free-text string to accommodate
    /// the wide variety of compounding notations.
    /// Examples: "mg/mL", "mg/g", "mg/patch".
    /// </summary>
    public string ConcentrationUnit { get; set; } = string.Empty;
}
