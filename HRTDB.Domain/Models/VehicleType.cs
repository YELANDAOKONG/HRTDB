namespace HRTDB.Domain.Models;

public sealed record VehicleType(string Value)
{
    public string Value { get; } = !string.IsNullOrWhiteSpace(Value) && Value == Value.Trim()
        ? Value : throw new ArgumentException("An identifier must be nonempty without surrounding whitespace.", nameof(Value));

    public static VehicleType Oil { get; } = new(nameof(Oil));
    public static VehicleType Aqueous { get; } = new(nameof(Aqueous));
    public static VehicleType Hydroalcoholic { get; } = new(nameof(Hydroalcoholic));

    public bool IsBuiltIn() =>
        this == Oil || this == Aqueous || this == Hydroalcoholic;
}
