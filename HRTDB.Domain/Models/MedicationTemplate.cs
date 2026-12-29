namespace HRTDB.Domain.Models;

public sealed class MedicationTemplate : TrackedRecord
{
    public Guid ProfileId { get; init; }
    public string Name { get; set; } = string.Empty;
    public DoseDefinition Dose { get; set => field = value.Copy(); } = new();

    public PlanDose CreatePlanDose() => new() { Dose = Dose };
}
