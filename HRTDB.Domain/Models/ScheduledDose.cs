using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

public sealed record ScheduledDose(Guid PlanDoseId, Guid MedicationId, DateTimeOffset ScheduledAt,
    RouteOfAdministration Route, decimal Quantity, MedicationDoseUnit Unit)
{
    public Guid ProfileId { get; init; }
}
