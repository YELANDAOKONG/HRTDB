namespace HRTDB.Domain.Models;

/// <summary>Quantity is a positive magnitude, or an absolute balance for a recount.</summary>
public sealed record StockEntry(Guid Id, DateTimeOffset RecordedAt, StockAction Action,
    decimal Quantity, string? Notes = null)
{
    public DateTimeOffset RecordedAt
    {
        get;
        init => field = value.ToUniversalTime();
    } = RecordedAt.ToUniversalTime();
}
