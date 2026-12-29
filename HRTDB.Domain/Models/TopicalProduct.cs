namespace HRTDB.Domain.Models;

public sealed record TopicalProduct(string Value)
{
    public string Value { get; } = !string.IsNullOrWhiteSpace(Value) && Value == Value.Trim()
        ? Value : throw new ArgumentException("An identifier must be nonempty without surrounding whitespace.", nameof(Value));

    public static TopicalProduct None { get; } = new(nameof(None));
    public static TopicalProduct Sunscreen { get; } = new(nameof(Sunscreen));
    public static TopicalProduct Moisturizer { get; } = new(nameof(Moisturizer));
}
