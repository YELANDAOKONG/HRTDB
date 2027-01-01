using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HRTDB.Entities.Encryption.Configurations;

internal sealed class UtcTicksConverter() : ValueConverter<DateTimeOffset, long>(
    instant => instant.UtcTicks,
    ticks => new DateTimeOffset(ticks, TimeSpan.Zero));
