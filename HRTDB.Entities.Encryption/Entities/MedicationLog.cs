using HRTDB.Domain.Enums;
using DomainMedicationLog = HRTDB.Domain.Models.MedicationLog;

namespace HRTDB.Entities.Encryption.Entities;

public class MedicationLog : DomainMedicationLog
{
    private MedicationLog? _startEvent;
    private MedicationLog? _removalEvent;
    private Domain.Models.Medication? _medication;

    public MedicationLog() { }

    private MedicationLog(DomainMedicationLog source) : base(source)
    {
        StartType = GetStartType(base.EventType);
        UpdateDeviceMedicationId();
    }

    /// <summary>Copies a domain event into a row that can be tracked by the context.</summary>
    public static MedicationLog FromDomain(DomainMedicationLog source) => new(source);

    /// <summary>Copies the event without its database navigation properties.</summary>
    public DomainMedicationLog ToDomain() => new(this);

    public override Guid? MedicationId
    {
        get => base.MedicationId;
        set
        {
            base.MedicationId = value;
            UpdateDeviceMedicationId();
        }
    }

    public override MedicationEventType EventType
    {
        get => base.EventType;
        set
        {
            base.EventType = value;
            StartType = GetStartType(value);
            UpdateDeviceMedicationId();
        }
    }

    public MedicationEventType? StartType { get; private set; }
    internal Guid DeviceMedicationId { get; private set; }

    public MedicationLog? StartEvent
    {
        get => _startEvent;
        set
        {
            if (value is not null)
            {
                RequireMatchingProfile(value.ProfileId);
            }
            _startEvent = value;
        }
    }

    public MedicationLog? RemovalEvent
    {
        get => _removalEvent;
        set
        {
            if (value is not null)
            {
                RequireMatchingProfile(value.ProfileId);
            }
            _removalEvent = value;
        }
    }

    public Domain.Models.Medication? Medication
    {
        get => _medication;
        set
        {
            if (value is not null)
            {
                RequireMatchingProfile(value.ProfileId);
            }
            _medication = value;
        }
    }

    // EF fixup copies the composite foreign key from a navigation, including the owner.
    private void RequireMatchingProfile(Guid profileId)
    {
        if (profileId != ProfileId)
        {
            throw new InvalidOperationException("Related medication records must belong to the same profile.");
        }
    }

    private void UpdateDeviceMedicationId() => DeviceMedicationId = base.EventType == MedicationEventType.Administration
        ? Guid.Empty
        : base.MedicationId.GetValueOrDefault();

    private static MedicationEventType? GetStartType(MedicationEventType eventType) => eventType switch
    {
        MedicationEventType.PatchRemoved => MedicationEventType.PatchApplied,
        MedicationEventType.ImplantRemoved => MedicationEventType.ImplantInserted,
        _ => null,
    };
}
