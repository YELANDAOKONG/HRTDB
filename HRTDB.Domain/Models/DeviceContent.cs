namespace HRTDB.Domain.Models;

/// <summary>Content of one patch or implant. The loaded mass may be unknown.</summary>
public sealed record DeviceContent(string Name, string? Code, decimal? LoadedMassMg = null);
