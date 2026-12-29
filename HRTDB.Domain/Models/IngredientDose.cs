using HRTDB.Domain.UnitConversion;

namespace HRTDB.Domain.Models;

/// <summary>Nominal ingredient content. For devices this is loaded mass, independent of release rate.</summary>
public sealed record IngredientDose(string Name, string? Code, decimal? CompoundMassMg,
    HormoneMass? Conversion, decimal? ActiveEquivalentMg)
{
    private IngredientDose() : this(string.Empty, null, null, null, null) { }

    // Storage order is local to the owner and does not affect ingredient identity.
    internal int Position { get; init; }

    public bool Equals(IngredientDose? other) => other is not null &&
        Name == other.Name && Code == other.Code && CompoundMassMg == other.CompoundMassMg &&
        Conversion == other.Conversion && ActiveEquivalentMg == other.ActiveEquivalentMg;

    public override int GetHashCode() => HashCode.Combine(Name, Code, CompoundMassMg, Conversion, ActiveEquivalentMg);
}
