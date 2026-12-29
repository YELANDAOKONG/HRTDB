using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

public sealed record AdministrationSite(BodyRegion Region, Laterality? Side = null, string? Description = null);
