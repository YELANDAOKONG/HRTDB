namespace HRTDB.Domain.Models;

public sealed record SublingualDetails(decimal DurationMinutes)
{
    public static SublingualDetails Quick { get; } = new(2);
    public static SublingualDetails Casual { get; } = new(5);
    public static SublingualDetails Standard { get; } = new(10);
    public static SublingualDetails Strict { get; } = new(15);
}
