namespace HRTDB.Domain.Models;

public sealed record BodyRegion(string Value)
{
    public string Value { get; } = !string.IsNullOrWhiteSpace(Value) && Value == Value.Trim()
        ? Value : throw new ArgumentException("An identifier must be nonempty without surrounding whitespace.", nameof(Value));

    public static BodyRegion Arm { get; } = new(nameof(Arm));
    public static BodyRegion UpperArm { get; } = new(nameof(UpperArm));
    public static BodyRegion Forearm { get; } = new(nameof(Forearm));
    public static BodyRegion Shoulder { get; } = new(nameof(Shoulder));
    public static BodyRegion Abdomen { get; } = new(nameof(Abdomen));
    public static BodyRegion Thigh { get; } = new(nameof(Thigh));
    public static BodyRegion Buttock { get; } = new(nameof(Buttock));
    public static BodyRegion Hip { get; } = new(nameof(Hip));
    public static BodyRegion Chest { get; } = new(nameof(Chest));
    public static BodyRegion Back { get; } = new(nameof(Back));
    public static BodyRegion Scrotum { get; } = new(nameof(Scrotum));
}
