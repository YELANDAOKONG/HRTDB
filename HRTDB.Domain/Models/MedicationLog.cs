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
        AdministrationSite = source.AdministrationSite;
        GelAreaCm2 = source.GelAreaCm2;
        GelWashAfterHours = source.GelWashAfterHours;
        SublingualDurationMinutes = source.SublingualDurationMinutes;
        PatchReleaseMcgPerDay = source.PatchReleaseMcgPerDay;
        PlannedWearHours = source.PlannedWearHours;
        Status = source.Status;
        PlanDoseId = source.PlanDoseId;
        ScheduledAt = source.ScheduledAt;
        DeferredUntil = source.DeferredUntil;
        ScheduledDose = source.ScheduledDose;
        ScheduledDoseUnit = source.ScheduledDoseUnit;
        Snapshot = source.Snapshot;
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

    public string? AdministrationSite { get; set; }
    public decimal? GelAreaCm2 { get; set; }
    public decimal? GelWashAfterHours { get; set; }
    public decimal? SublingualDurationMinutes { get; set; }
    public decimal? PatchReleaseMcgPerDay { get; set; }
    public decimal? PlannedWearHours { get; set; }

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
    public decimal? ScheduledDose { get; set; }
    public MedicationDoseUnit? ScheduledDoseUnit { get; set; }

    /// <summary>Copy a planned occurrence without assuming it was taken.</summary>
    public void LinkSchedule(ScheduledDose scheduled)
    {
        if (ProfileId != scheduled.ProfileId)
        {
            throw new ArgumentException("Scheduled dose belongs to a different profile.", nameof(scheduled));
        }

        if (Snapshot is { MedicationId: null } || scheduled.MedicationId == Guid.Empty ||
            (MedicationId.HasValue && MedicationId != scheduled.MedicationId))
        {
            throw new ArgumentException("Scheduled medication mismatch.", nameof(scheduled));
        }

        MedicationId = scheduled.MedicationId;
        PlanDoseId = scheduled.PlanDoseId;
        ScheduledAt = scheduled.ScheduledAt;
        ScheduledDose = scheduled.Quantity;
        ScheduledDoseUnit = scheduled.Unit;
        Route = scheduled.Route;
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
            RequireDirectAdministration();
            if (Snapshot is not { MedicationId: null } snapshot || IsDoseUnknown)
            {
                throw new InvalidOperationException("A direct administration requires a recorded dose snapshot.");
            }

            Snapshot = snapshot.WithDose(Dose, DoseUnit);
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

        Snapshot = Snapshot is { } existing && existing.MedicationId == MedicationId
            ? existing.WithDose(Dose, DoseUnit)
            : DoseSnapshot.Capture(product, Dose, DoseUnit);
        if (EventType == MedicationEventType.PatchApplied)
            PatchReleaseMcgPerDay ??= Snapshot.PatchReleaseMcgPerDay;
    }

    private void RequireDirectAdministration()
    {
        if (InventoryLotId.HasValue)
        {
            throw new InvalidOperationException("A direct administration cannot reference an inventory lot.");
        }

        if (MedicationId.HasValue || PlanDoseId.HasValue || StartEventId.HasValue || Status != MedicationStatus.Completed ||
            EventType != MedicationEventType.Administration || !Enum.IsDefined(Route) ||
            Route is RouteOfAdministration.TransdermalPatch or RouteOfAdministration.Implant)
        {
            throw new InvalidOperationException("Direct entry is only available for completed standalone administrations.");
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
