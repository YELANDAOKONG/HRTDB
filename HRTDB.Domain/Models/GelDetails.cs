namespace HRTDB.Domain.Models;

public sealed record GelDetails(decimal? AreaCm2 = null, decimal? WashAfterHours = null,
    TopicalProduct? CoApplied = null, string? ProductName = null);
