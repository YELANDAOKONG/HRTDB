namespace HRTDB.Domain.Models;

/// <summary>The measured or reported mass of one ingredient in a single administration.</summary>
public sealed record IngredientAmount(string Name, string? Code, decimal MassMg);
