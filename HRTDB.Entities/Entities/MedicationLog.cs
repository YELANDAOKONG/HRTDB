using HRTDB.Domain.Enums;

namespace HRTDB.Entities.Entities;

public class MedicationLog : Domain.Models.MedicationLog
{
    public override MedicationEventType EventType
    {
        get => base.EventType;
        set
        {
            base.EventType = value;
            StartType = value switch
            {
                MedicationEventType.PatchRemoved => MedicationEventType.PatchApplied,
                MedicationEventType.ImplantRemoved => MedicationEventType.ImplantInserted,
                _ => null
            };
        }
    }

    public MedicationEventType? StartType { get; private set; }

    public MedicationLog? StartEvent { get; set; }
    public MedicationLog? RemovalEvent { get; set; }
    public Medication Medication { get; set; } = null!;
}
