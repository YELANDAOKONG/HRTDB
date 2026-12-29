using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>Exactly one source. Device content describes a single physical device.</summary>
public sealed record DoseDefinition
{
    public Guid? MedicationId { get; init; }
    public CompoundInfo? Formulation { get; init; }
    private List<IngredientAmount> _amounts = [];
    public IReadOnlyList<IngredientAmount> DirectIngredients
    {
        get => _amounts.OrderBy(i => i.Position).ToArray();
        init => _amounts = [.. value.Select((item, index) => item with { Position = index })];
    }
    public DeviceContent? Device { get; init; }
    public decimal? Quantity { get; init; }
    public MedicationDoseUnit? Unit { get; init; }
    public RouteOfAdministration Route { get; init; }
    public AdministrationDetails Administration { get; init; } = new();

    public void Validate()
    {
        var sources = (MedicationId.HasValue ? 1 : 0) + (Formulation is null ? 0 : 1) +
            (_amounts.Count == 0 ? 0 : 1) + (Device is null ? 0 : 1);
        if (sources != 1 || MedicationId == Guid.Empty || Administration is null || !Administration.IsValidFor(Route) ||
            (Unit is { } unit && !Enum.IsDefined(unit)))
        {
            throw new ArgumentException("Specify one dose source and valid administration details.");
        }

        if (Route is RouteOfAdministration.TransdermalPatch or RouteOfAdministration.Implant)
        {
            var expected = Route == RouteOfAdministration.TransdermalPatch ? MedicationDoseUnit.Patch : MedicationDoseUnit.Implant;
            if (Quantity != 1 || Unit != expected || (MedicationId is null && Device is null) ||
                (Device != null && (string.IsNullOrWhiteSpace(Device.Name) || Device.LoadedMassMg is <= 0)))
            {
                throw new ArgumentException("Each device requires a product or named content and one matching device unit.");
            }
            return;
        }

        if (Device != null || Unit is MedicationDoseUnit.Patch or MedicationDoseUnit.Implant ||
            (_amounts.Count == 0 ? Quantity is not > 0 || Unit is null : Quantity != null || Unit != null))
        {
            throw new ArgumentException("Invalid preparation quantity or ingredient dose.");
        }
        if (Formulation != null)
        {
            _ = DoseSnapshot.CaptureDirect(Formulation, Quantity!.Value, Unit!.Value);
        }
        if (_amounts.Count > 0)
        {
            _ = DoseSnapshot.CaptureDirect(_amounts);
        }
    }

    internal DoseSnapshot Capture(Medication? product) => this switch
    {
        { Device: { } device } => DoseSnapshot.CaptureDevice(device, Unit!.Value, Administration.Patch?.ReleaseMcgPerDay),
        { Formulation: { } formulation } => DoseSnapshot.CaptureDirect(formulation, Quantity!.Value, Unit!.Value),
        { MedicationId: null } => DoseSnapshot.CaptureDirect(_amounts),
        _ => DoseSnapshot.Capture(product!, Quantity, Unit),
    };

    // Each aggregate owns its own copy, including scheduled history.
    public DoseDefinition Copy() => this with
    {
        DirectIngredients = DirectIngredients,
        Formulation = Formulation?.Copy(),
        Administration = Administration.Copy(),
        Device = Device is null ? null : Device with { },
    };
}
