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
    // Storage order is local to the owner and does not affect ingredient identity.
    internal int Position { get; init; }

    public bool Equals(ActiveIngredient? other) => other is not null &&
        SubstanceName == other.SubstanceName && SubstanceCode == other.SubstanceCode && Strength == other.Strength &&
        PerUnit == other.PerUnit && IsPercent == other.IsPercent;

    public override int GetHashCode() => HashCode.Combine(SubstanceName, SubstanceCode, Strength, PerUnit, IsPercent);

    // Percent is g per 100 g or g per 100 mL.
    public decimal MilligramsPerUnit() => IsPercent ? Strength * 10m : Strength;
}
