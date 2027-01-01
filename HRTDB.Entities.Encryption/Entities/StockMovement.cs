using HRTDB.Domain.Models;

namespace HRTDB.Entities.Encryption.Entities;

public sealed record StockMovement(Guid Id, int Position, DateTimeOffset RecordedAt, StockAction Action,
    decimal Quantity, string? Notes)
{
    public StockMovement(StockEntry entry, int position)
        : this(entry.Id, position, entry.RecordedAt, entry.Action, entry.Quantity, entry.Notes) { }
}
