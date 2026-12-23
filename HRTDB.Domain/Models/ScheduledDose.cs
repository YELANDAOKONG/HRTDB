using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

public sealed record ScheduledDose(Guid PlanDoseId, Guid MedicationId, DateTimeOffset ScheduledAt,
    RouteOfAdministration Route, decimal Quantity, MedicationDoseUnit Unit)
{
    public DateTimeOffset ScheduledAt
    {
        get;
        init => field = value.ToUniversalTime();
    } = ScheduledAt.ToUniversalTime();

    public Guid ProfileId { get; init; }
}
