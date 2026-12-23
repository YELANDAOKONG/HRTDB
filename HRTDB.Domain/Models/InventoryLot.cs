using System.Collections.Immutable;
using HRTDB.Domain.Enums;
using Newtonsoft.Json;

namespace HRTDB.Domain.Models;

public enum StockAction { Receipt, Use, Loss, Recount }

/// <summary>Quantity is a positive magnitude, or an absolute balance for a recount.</summary>
public sealed record StockEntry(Guid Id, DateTimeOffset RecordedAt, StockAction Action,
    decimal Quantity, string? Notes = null);

public sealed class InventoryLot : TrackedRecord
{
    public Guid ProfileId { get; init; }
    public Guid MedicationId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public DateOnly? ExpiresOn { get; set; }
    public DateOnly? OpenedOn { get; set; }
    public MedicationDoseUnit Unit { get; init; }
    public decimal? LowStockThreshold { get; set; }

    [JsonProperty]
    public ImmutableList<StockEntry> Entries { get; private set; } = [];

    [JsonIgnore]
    public decimal Remaining => Entries.Aggregate(0m, Apply);

    [JsonIgnore]
    public bool IsLow => Remaining <= LowStockThreshold;

    public void Record(StockEntry entry)
    {
        var previous = Entries.FirstOrDefault(item => item.Id == entry.Id);
        if (previous == entry) return;
        if (previous != null) throw new ArgumentException("Conflicting stock entry ID.");
        Apply(Remaining, entry);
        Entries = Entries.Add(entry);
    }

    private static decimal Apply(decimal balance, StockEntry entry)
    {
        if (entry.Id == Guid.Empty || entry.RecordedAt == default || entry.Quantity < 0 ||
            (entry.Quantity == 0 && entry.Action != StockAction.Recount))
            throw new ArgumentException("Invalid inventory transaction.");

        var remaining = entry.Action switch
        {
            StockAction.Receipt => balance + entry.Quantity,
            StockAction.Recount => entry.Quantity,
            StockAction.Use or StockAction.Loss => balance - entry.Quantity,
            _ => throw new ArgumentOutOfRangeException(nameof(entry))
        };
        return remaining >= 0 ? remaining : throw new InvalidOperationException("Insufficient stock.");
    }
}
