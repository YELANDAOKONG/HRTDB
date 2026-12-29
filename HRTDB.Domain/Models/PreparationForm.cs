namespace HRTDB.Domain.Models;

public sealed record PreparationForm(string Value)
{
    public string Value { get; } = !string.IsNullOrWhiteSpace(Value) && Value == Value.Trim()
        ? Value : throw new ArgumentException("An identifier must be nonempty without surrounding whitespace.", nameof(Value));

    public static PreparationForm Solution { get; } = new(nameof(Solution));
    public static PreparationForm Suspension { get; } = new(nameof(Suspension));
    public static PreparationForm Emulsion { get; } = new(nameof(Emulsion));
    public static PreparationForm Gel { get; } = new(nameof(Gel));
    public static PreparationForm Cream { get; } = new(nameof(Cream));
    public static PreparationForm Tablet { get; } = new(nameof(Tablet));
    public static PreparationForm Capsule { get; } = new(nameof(Capsule));
    public static PreparationForm Patch { get; } = new(nameof(Patch));
    public static PreparationForm Implant { get; } = new(nameof(Implant));
    public static PreparationForm PowderForSuspension { get; } = new(nameof(PowderForSuspension));

    public bool IsBuiltIn() =>
        this == Solution || this == Suspension || this == Emulsion ||
        this == Gel || this == Cream || this == Tablet ||
        this == Capsule || this == Patch || this == Implant ||
        this == PowderForSuspension;
}
