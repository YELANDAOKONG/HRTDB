using HRTDB.Domain.Enums;
using DomainMedicationLog = HRTDB.Domain.Models.MedicationLog;

namespace HRTDB.Entities.Entities;

public class MedicationLog : DomainMedicationLog
{
    public MedicationLog() { }

    private MedicationLog(DomainMedicationLog source) : base(source)
    {
        StartType = GetStartType(EventType);
    }

    /// <summary>Copies a domain event into a row that can be tracked by the context.</summary>
    public static MedicationLog FromDomain(DomainMedicationLog source) => new(source);

    /// <summary>Copies the event without its database navigation properties.</summary>
    public DomainMedicationLog ToDomain() => new(this);

    public override MedicationEventType EventType
    {
        get => base.EventType;
        set
        {
            base.EventType = value;
            StartType = GetStartType(value);
        }
    }

    public MedicationEventType? StartType { get; private set; }

    public MedicationLog? StartEvent { get; set; }
    public MedicationLog? RemovalEvent { get; set; }
    public Domain.Models.Medication Medication { get; set; } = null!;

    private static MedicationEventType? GetStartType(MedicationEventType eventType) => eventType switch
    {
        MedicationEventType.PatchRemoved => MedicationEventType.PatchApplied,
        MedicationEventType.ImplantRemoved => MedicationEventType.ImplantInserted,
        _ => null,
    };
}
