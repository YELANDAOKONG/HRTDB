using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>Label strength in mg per preparation unit or percent by weight or volume.</summary>
public sealed record ActiveIngredient(
    string SubstanceName,
    string? SubstanceCode,
    decimal Strength,
    MedicationDoseUnit PerUnit,
    bool IsPercent = false)
{
    // Percent is g per 100 g or g per 100 mL.
    public decimal MilligramsPerUnit() => IsPercent ? Strength * 10m : Strength;
}
