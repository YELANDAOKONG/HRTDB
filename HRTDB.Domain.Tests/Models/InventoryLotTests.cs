using HRTDB.Domain.Models;

namespace HRTDB.Domain.Tests.Models;

public sealed class InventoryLotTests
{
    private static readonly DateTimeOffset _recordedAt = new(2025, 1, 6, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Remaining_MixedTransactions_FoldsFractionalQuantitiesInLedgerOrder()
    {
        var lot = new InventoryLot();
        Assert.Equal(0m, lot.Remaining);

        lot.Record(Entry(StockAction.Receipt, 10.5m));
        Assert.Equal(10.5m, lot.Remaining);
        lot.Record(Entry(StockAction.Use, 2.25m));
        Assert.Equal(8.25m, lot.Remaining);
        lot.Record(Entry(StockAction.Loss, 1.5m));
        Assert.Equal(6.75m, lot.Remaining);
        lot.Record(Entry(StockAction.Recount, 4.25m));
        Assert.Equal(4.25m, lot.Remaining);

        var backdatedUse = Entry(StockAction.Use, 0.25m) with { RecordedAt = _recordedAt.AddDays(-1) };
        lot.Record(backdatedUse);

        Assert.Equal(4m, lot.Remaining);
        Assert.Equal(backdatedUse, lot.Entries[^1]);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void IsLow_RemainingQuantity_UsesInclusiveConfiguredThreshold(int? threshold, bool expected)
    {
        var lot = new InventoryLot { LowStockThreshold = threshold };
        lot.Record(Entry(StockAction.Receipt, 2m));

        Assert.Equal(expected, lot.IsLow);
    }

    [Fact]
    public void Record_ZeroRecount_ClearsBalance()
    {
        var lot = new InventoryLot { LowStockThreshold = 0m };
        lot.Record(Entry(StockAction.Receipt, 2.5m));

        lot.Record(Entry(StockAction.Recount, 0m));

        Assert.Equal(0m, lot.Remaining);
        Assert.True(lot.IsLow);
    }

    [Theory]
    [InlineData(StockAction.Use)]
    [InlineData(StockAction.Loss)]
    public void Record_RemovalExactlyEqualToBalance_AllowsZeroRemaining(StockAction action)
    {
        var lot = new InventoryLot();
        lot.Record(Entry(StockAction.Receipt, 2.5m));

        lot.Record(Entry(action, 2.5m));

        Assert.Equal(0m, lot.Remaining);
    }

    [Theory]
    [InlineData(StockAction.Use)]
    [InlineData(StockAction.Loss)]
    public void Record_RemovalExceedingBalance_RejectsWithoutChangingLedger(StockAction action)
    {
        var lot = new InventoryLot();
        var receipt = Entry(StockAction.Receipt, 2m);
        lot.Record(receipt);

        Assert.Throws<InvalidOperationException>(() => lot.Record(Entry(action, 2.001m)));

        Assert.Equal(receipt, Assert.Single(lot.Entries));
        Assert.Equal(2m, lot.Remaining);
    }

    [Fact]
    public void Record_SameEntryId_DeduplicatesReplayAndRejectsConflictingQuantity()
    {
        var lot = new InventoryLot();
        var receipt = Entry(StockAction.Receipt, 2m);
        lot.Record(receipt);

        lot.Record(receipt with { });
        Assert.Throws<ArgumentException>(() => lot.Record(receipt with { Quantity = 3m }));

        Assert.Equal(receipt, Assert.Single(lot.Entries));
        Assert.Equal(2m, lot.Remaining);
    }

    [Theory]
    [InlineData(StockAction.Receipt, 0)]
    [InlineData(StockAction.Use, 0)]
    [InlineData(StockAction.Loss, 0)]
    [InlineData(StockAction.Receipt, -1)]
    [InlineData(StockAction.Recount, -1)]
    public void Record_InvalidQuantity_RejectsWithoutAppending(StockAction action, int quantity)
    {
        var lot = new InventoryLot();

        Assert.Throws<ArgumentException>(() => lot.Record(Entry(action, quantity)));

        Assert.Empty(lot.Entries);
    }

    [Fact]
    public void Record_MissingIdOrTimestamp_RejectsWithoutAppending()
    {
        var lot = new InventoryLot();
        var entry = Entry(StockAction.Receipt, 1m);

        Assert.Throws<ArgumentException>(() => lot.Record(entry with { Id = Guid.Empty }));
        Assert.Throws<ArgumentException>(() => lot.Record(entry with { RecordedAt = default }));

        Assert.Empty(lot.Entries);
    }

    [Fact]
    public void Record_UndefinedAction_RejectsWithoutAppending()
    {
        var lot = new InventoryLot();

        Assert.Throws<ArgumentOutOfRangeException>("entry", () => lot.Record(Entry((StockAction)(-1), 1m)));

        Assert.Empty(lot.Entries);
    }

    private static StockEntry Entry(StockAction action, decimal quantity) =>
        new(Guid.NewGuid(), _recordedAt, action, quantity);
}
