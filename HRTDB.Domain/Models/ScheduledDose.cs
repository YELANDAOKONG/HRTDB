namespace HRTDB.Domain.Models;

public sealed record ScheduledDose(Guid PlanDoseId, DateTimeOffset ScheduledAt, DoseDefinition Dose)
{
    public DateTimeOffset ScheduledAt
    {
        get;
        init => field = value.ToUniversalTime();
    } = ScheduledAt.ToUniversalTime();

    public Guid ProfileId { get; init; }
}
