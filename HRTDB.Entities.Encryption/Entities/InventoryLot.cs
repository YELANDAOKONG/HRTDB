using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;
using DomainLot = HRTDB.Domain.Models.InventoryLot;

namespace HRTDB.Entities.Encryption.Entities;

/// <summary>Stores the immutable domain ledger as ordered relational rows.</summary>
public sealed class InventoryLot : TrackedRecord
{
    public Guid ProfileId { get; init; }
    public Guid MedicationId { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiresOn { get; set; }
    public DateOnly? OpenedOn { get; set; }
    public MedicationDoseUnit Unit { get; init; }
    public decimal? LowStockThreshold { get; set; }
    public List<StockMovement> Entries { get; } = [];

    public static InventoryLot FromDomain(DomainLot lot)
    {
        var row = new InventoryLot
        {
            Id = lot.Id, CreatedAt = lot.CreatedAt, UpdatedAt = lot.UpdatedAt, ArchivedAt = lot.ArchivedAt,
            ProfileId = lot.ProfileId, MedicationId = lot.MedicationId, BatchNumber = lot.BatchNumber,
            ExpiresOn = lot.ExpiresOn, OpenedOn = lot.OpenedOn, Unit = lot.Unit,
            LowStockThreshold = lot.LowStockThreshold
        };
        row.Entries.AddRange(lot.Entries.Select((entry, position) => new StockMovement(entry, position)));
        return row;
    }

    public DomainLot ToDomain()
    {
        var lot = new DomainLot
        {
            Id = Id, CreatedAt = CreatedAt, UpdatedAt = UpdatedAt, ArchivedAt = ArchivedAt,
            ProfileId = ProfileId, MedicationId = MedicationId, BatchNumber = BatchNumber,
            ExpiresOn = ExpiresOn, OpenedOn = OpenedOn, Unit = Unit, LowStockThreshold = LowStockThreshold
        };
        foreach (var entry in Entries.OrderBy(e => e.Position))
        {
            lot.Record(new StockEntry(entry.Id, entry.RecordedAt, entry.Action, entry.Quantity, entry.Notes));
        }
        return lot;
    }
}
