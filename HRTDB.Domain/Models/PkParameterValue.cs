namespace HRTDB.Domain.Models;

/// <summary>Zero-based coordinates within one optional UTC frame.</summary>
public sealed record PkParameterValue
{
    public int Row { get; init; }
    public int Column { get; init; }
    public decimal Value { get; init; }
    public DateTimeOffset? At
    {
        get;
        init => field = value?.ToUniversalTime();
    }
}
