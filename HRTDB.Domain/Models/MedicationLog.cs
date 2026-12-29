using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// Records a medication event or the outcome of a scheduled dose.
/// </summary>
/// <remarks>
/// Timestamps use UTC <see cref="DateOnly"/> + optional <see cref="TimeOnly"/>.
/// When the exact time is unknown, <see cref="Time"/> is <c>null</c> and
/// <see cref="IsTimestampEstimated"/> should be set to <c>true</c>.
/// Similarly, use <see cref="IsDoseEstimated"/> when the exact dose was not measured
/// (e.g., a forgotten or reconstructed entry).
/// </remarks>
public class MedicationLog : TrackedRecord
{
    private Guid? _medicationId;
    private MedicationEventType _eventType;

    public MedicationLog() { }

    /// <summary>Copies the event, including its original dose snapshot.</summary>
    public MedicationLog(MedicationLog source)
    {
        ArgumentNullException.ThrowIfNull(source);

        Id = source.Id;
        CreatedAt = source.CreatedAt;
        UpdatedAt = source.UpdatedAt;
        ArchivedAt = source.ArchivedAt;
        ProfileId = source.ProfileId;
        _medicationId = source.MedicationId;
        InventoryLotId = source.InventoryLotId;
        Date = source.Date;
        Time = source.Time;
        IsTimestampEstimated = source.IsTimestampEstimated;
        _eventType = source.EventType;
        StartEventId = source.StartEventId;
        Administration = source.Administration;
        BodyWeightKg = source.BodyWeightKg;
        EstimationInputs = [.. source.EstimationInputs.Select(input => input with { })];
        Status = source.Status;
        PlanDoseId = source.PlanDoseId;
        ScheduledAt = source.ScheduledAt;
        DeferredUntil = source.DeferredUntil;
        PlannedDose = source.PlannedDose;
        Snapshot = source.Snapshot?.Copy();
        SourceApp = source.SourceApp;
        ExternalId = source.ExternalId;
        Dose = source.Dose;
        DoseUnit = source.DoseUnit;
        IsDoseEstimated = source.IsDoseEstimated;
        IsDoseUnknown = source.IsDoseUnknown;
        Route = source.Route;
        Notes = source.Notes;
    }

    public Guid ProfileId { get; init; }

    /// <summary>
    /// Reference to the <see cref="Medication"/> that was administered, or null for direct entry.
    /// </summary>
    public virtual Guid? MedicationId
    {
        get => _medicationId;
        set => _medicationId = value;
    }

    /// <summary>Optional inventory lot used for the completed dose. This reference does not change stock.</summary>
    public Guid? InventoryLotId { get; set; }

    // ── Timestamp ────────────────────────────────────────────────────────────

    /// <summary>UTC calendar date on which the medication was taken.</summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// UTC time of administration.
    /// <c>null</c> when only the date is known or when the time was not recorded.
    /// </summary>
    public TimeOnly? Time { get; set; }

    /// <summary>
    /// <c>true</c> if the recorded date/time is an approximation rather than
    /// the precise moment of administration (e.g., the user forgot and is
    /// reconstructing from memory).
    /// </summary>
    public bool IsTimestampEstimated { get; set; }

    public virtual MedicationEventType EventType
    {
        get => _eventType;
        set => _eventType = value;
    }

    /// <summary>Removal events reference the individual application or insertion.</summary>
    public Guid? StartEventId { get; set; }

    public AdministrationDetails Administration { get; set => field = value.Copy(); } = new();
    public decimal? BodyWeightKg { get; set; }
    public List<DoseEstimationInput> EstimationInputs { get; set; } = [];

    public MedicationStatus Status { get; set; }
    public Guid? PlanDoseId { get; set; }
    public DateTimeOffset? ScheduledAt
    {
        get;
        set => field = value?.ToUniversalTime();
    }
    public DateTimeOffset? DeferredUntil
    {
        get;
        set => field = value?.ToUniversalTime();
    }
    public DoseDefinition? PlannedDose { get; set => field = value?.Copy(); }

    /// <summary>Copy a planned occurrence without assuming it was taken.</summary>
    public void LinkSchedule(ScheduledDose scheduled)
    {
        if (ProfileId != scheduled.ProfileId)
        {
            throw new ArgumentException("Scheduled dose belongs to a different profile.", nameof(scheduled));
        }

        if (scheduled.PlanDoseId == Guid.Empty || scheduled.Dose.MedicationId == Guid.Empty ||
            (Snapshot != null && Snapshot.MedicationId != scheduled.Dose.MedicationId) ||
            (MedicationId.HasValue && MedicationId != scheduled.Dose.MedicationId))
        {
            throw new ArgumentException("Scheduled medication mismatch.", nameof(scheduled));
        }

        scheduled.Dose.Validate();
        MedicationId = scheduled.Dose.MedicationId;
        PlanDoseId = scheduled.PlanDoseId;
        ScheduledAt = scheduled.ScheduledAt;
        PlannedDose = scheduled.Dose;
        if (Snapshot is null)
        {
            Route = scheduled.Dose.Route;
        }
    }

    /// <summary>Record the actual dose only after the caller confirms administration.</summary>
    public void RecordAdministration(DoseDefinition dose, Medication? product = null)
    {
        dose.Validate();
        if (Status != MedicationStatus.Completed || dose.MedicationId != product?.Id ||
            (product != null && product.ProfileId != ProfileId) || (PlannedDose != null && PlannedDose.MedicationId != dose.MedicationId) ||
            StartEventId != null || (product is null && InventoryLotId != null))
        {
            throw new InvalidOperationException("Administration does not match the record or product.");
        }

        var snapshot = dose.Capture(product);
        MedicationId = dose.MedicationId;
        Route = dose.Route;
        EventType = Route switch
        {
            RouteOfAdministration.TransdermalPatch => MedicationEventType.PatchApplied,
            RouteOfAdministration.Implant => MedicationEventType.ImplantInserted,
            _ => MedicationEventType.Administration,
        };
        Administration = dose.Administration;
        Dose = dose.Quantity;
        DoseUnit = dose.Unit;
        IsDoseUnknown = false;
        Snapshot = snapshot;
        CopyReleaseRate();
    }

    private void CopyReleaseRate()
    {
        if (EventType == MedicationEventType.PatchApplied && Administration.Patch?.ReleaseMcgPerDay is null &&
            Snapshot?.PatchReleaseMcgPerDay is { } rate)
        {
            Administration = Administration with { Patch = new(rate, Administration.Patch?.PlannedWearHours) };
        }
    }

    public void ValidateDetails()
    {
        if (Administration is null || !Administration.IsValidFor(Route) || BodyWeightKg is <= 0 ||
            !Enum.IsDefined(EventType) || !Enum.IsDefined(Status) ||
            EstimationInputs.Any(input => input is null || !input.IsValid()) ||
            EstimationInputs.DistinctBy(input => (input.AlgorithmId, input.Name)).Count() != EstimationInputs.Count ||
            ((Status != MedicationStatus.Completed || StartEventId != null) &&
                (Administration != new AdministrationDetails() || EstimationInputs.Count != 0)))
        {
            throw new ArgumentException("Invalid administration details or estimation inputs.");
        }

        if (PlanDoseId.HasValue != (PlannedDose != null) || PlanDoseId.HasValue != ScheduledAt.HasValue ||
            (PlannedDose != null && PlannedDose.MedicationId != MedicationId) ||
            (MedicationId is null && Status != MedicationStatus.Completed && PlannedDose is null))
        {
            throw new ArgumentException("Invalid scheduled dose reference.");
        }
        PlannedDose?.Validate();
        if (!HasValidEvent() || (Status == MedicationStatus.Deferred) != DeferredUntil.HasValue ||
            DeferredUntil <= ScheduledAt || StartEventId == Id)
        {
            throw new ArgumentException("Inconsistent medication event, status or dose.");
        }
    }

    private bool HasValidEvent()
    {
        var noDose = Dose is null && DoseUnit is null && !IsDoseUnknown && !IsDoseEstimated;
        if (Status != MedicationStatus.Completed)
        {
            return EventType == MedicationEventType.Administration && StartEventId == null && noDose;
        }
        if (StartEventId.HasValue)
        {
            return noDose && PlanDoseId is null && (EventType, Route) is
                (MedicationEventType.PatchRemoved, RouteOfAdministration.TransdermalPatch) or
                (MedicationEventType.ImplantRemoved, RouteOfAdministration.Implant);
        }
        if (EventType == MedicationEventType.PatchApplied)
        {
            return Route == RouteOfAdministration.TransdermalPatch && Dose == 1 &&
                DoseUnit == MedicationDoseUnit.Patch && !IsDoseUnknown;
        }
        if (EventType == MedicationEventType.ImplantInserted)
        {
            return Route == RouteOfAdministration.Implant && Dose == 1 &&
                DoseUnit == MedicationDoseUnit.Implant && !IsDoseUnknown;
        }
        if (EventType != MedicationEventType.Administration ||
            Route is RouteOfAdministration.TransdermalPatch or RouteOfAdministration.Implant)
        {
            return false;
        }
        if (IsDoseUnknown)
        {
            return MedicationId != null && !IsDoseEstimated && Dose is null && DoseUnit is null;
        }
        return (MedicationId is null && Dose is null && DoseUnit is null) ||
            (Dose > 0 && DoseUnit is { } unit && Enum.IsDefined(unit) &&
                unit is not (MedicationDoseUnit.Patch or MedicationDoseUnit.Implant));
    }

    [Newtonsoft.Json.JsonProperty]
    public DoseSnapshot? Snapshot { get; private set; }

    /// <summary>Record the known mass of each ingredient without a product or a preparation quantity.</summary>
    public void CaptureDirectDose(IEnumerable<IngredientAmount> amounts)
    {
        RequireDirectAdministration();
        Snapshot = DoseSnapshot.CaptureDirect(amounts);
        Dose = null;
        DoseUnit = null;
        IsDoseUnknown = false;
    }

    /// <summary>Record the amount actually administered from a one-off preparation and its strength.</summary>
    public void CaptureDirectDose(CompoundInfo formulation, decimal quantity, MedicationDoseUnit unit)
    {
        RequireDirectAdministration();
        Snapshot = DoseSnapshot.CaptureDirect(formulation, quantity, unit);
        Dose = quantity;
        DoseUnit = unit;
        IsDoseUnknown = false;
    }

    /// <summary>Capture the product once, or validate a direct entry. Corrections reuse the original formulation.</summary>
    public void CaptureDose(Medication? product)
    {
        if (product is null)
        {
            if (MedicationId.HasValue || InventoryLotId.HasValue)
            {
                throw new InvalidOperationException("A direct dose cannot reference a medication or inventory lot.");
            }
            if (Status != MedicationStatus.Completed ||
                EventType is MedicationEventType.PatchRemoved or MedicationEventType.ImplantRemoved)
            {
                Snapshot = null;
                return;
            }
            if (EventType == MedicationEventType.Administration)
            {
                RequireDirectAdministration();
            }
            if (Snapshot is not { MedicationId: null } snapshot || IsDoseUnknown)
            {
                throw new InvalidOperationException("A direct administration requires a recorded dose snapshot.");
            }

            if (snapshot.Quantity != Dose || snapshot.Unit != DoseUnit)
            {
                Snapshot = snapshot.WithDose(Dose, DoseUnit);
            }
            return;
        }

        if (product.ProfileId != ProfileId)
        {
            throw new ArgumentException("Medication belongs to a different profile.", nameof(product));
        }

        if (product.Id != MedicationId)
            throw new ArgumentException("Medication ID mismatch.", nameof(product));
        if (Status != MedicationStatus.Completed ||
            EventType is MedicationEventType.PatchRemoved or MedicationEventType.ImplantRemoved)
        {
            Snapshot = null;
            return;
        }

        if (Snapshot is not { } existing || existing.MedicationId != MedicationId)
        {
            Snapshot = DoseSnapshot.Capture(product, Dose, DoseUnit);
        }
        else if (existing.Quantity != Dose || existing.Unit != DoseUnit)
        {
            Snapshot = existing.WithDose(Dose, DoseUnit);
        }
        CopyReleaseRate();
    }

    private void RequireDirectAdministration()
    {
        if (InventoryLotId.HasValue)
        {
            throw new InvalidOperationException("A direct administration cannot reference an inventory lot.");
        }

        if (MedicationId.HasValue || StartEventId.HasValue || Status != MedicationStatus.Completed ||
            EventType != MedicationEventType.Administration || !Enum.IsDefined(Route) ||
            Route is RouteOfAdministration.TransdermalPatch or RouteOfAdministration.Implant)
        {
            throw new InvalidOperationException("Direct entry is only available for completed administrations.");
        }
    }

    public string? SourceApp { get; set; }
    public string? ExternalId { get; set; }

    // ── Dose ─────────────────────────────────────────────────────────────────

    /// <summary>Original quantity. Record one device per start event and no dose on removal.</summary>
    public decimal? Dose { get; set; }

    /// <summary>Unit corresponding to <see cref="Dose"/>.</summary>
    public MedicationDoseUnit? DoseUnit { get; set; }

    /// <summary>
    /// <c>true</c> if the recorded dose is an approximation rather than a
    /// precisely measured amount (e.g., the user forgot the exact quantity).
    /// </summary>
    public bool IsDoseEstimated { get; set; }

    /// <summary>Administration confirmed with no known quantity or unit.</summary>
    public bool IsDoseUnknown { get; set; }

    // ── Administration ───────────────────────────────────────────────────────

    /// <summary>Route by which the medication was administered.</summary>
    public RouteOfAdministration Route { get; set; }

    /// <summary>Optional free-text notes for this log entry.</summary>
    public string? Notes { get; set; }
}
