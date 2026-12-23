using HRTDB.Domain.UnitConversion;

namespace HRTDB.Domain.Models;

/// <summary>Nominal ingredient content. For devices this is loaded mass, independent of release rate.</summary>
public sealed record IngredientDose(string Name, string? Code, decimal? CompoundMassMg,
    HormoneMass? Conversion, decimal? ActiveEquivalentMg);
