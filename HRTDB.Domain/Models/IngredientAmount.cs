namespace HRTDB.Domain.Models;

/// <summary>The measured or reported mass of one ingredient in a single administration.</summary>
public sealed record IngredientAmount(string Name, string? Code, decimal MassMg)
{
    // Storage order is local to the owner and does not affect ingredient identity.
    internal int Position { get; init; }

    public bool Equals(IngredientAmount? other) => other is not null &&
        Name == other.Name && Code == other.Code && MassMg == other.MassMg;

    public override int GetHashCode() => HashCode.Combine(Name, Code, MassMg);
}
