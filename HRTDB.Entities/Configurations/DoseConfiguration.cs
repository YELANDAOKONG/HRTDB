using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Configurations;

internal static class DoseConfiguration
{
    internal const string DetailConstraint = """
        (GelAreaCm2 IS NULL OR (Route = 'TransdermalGel' AND CAST(GelAreaCm2 AS REAL) > 0))
        AND (GelWashAfterHours IS NULL OR (Route = 'TransdermalGel' AND CAST(GelWashAfterHours AS REAL) >= 0))
        AND (CoApplied IS NULL OR Route = 'TransdermalGel')
        AND (CoAppliedName IS NULL OR CoApplied IS NOT NULL)
        AND (SublingualDurationMinutes IS NULL OR (Route = 'Sublingual' AND CAST(SublingualDurationMinutes AS REAL) > 0))
        AND (PatchReleaseMcgPerDay IS NULL OR (Route = 'TransdermalPatch' AND CAST(PatchReleaseMcgPerDay AS REAL) > 0))
        AND (PlannedWearHours IS NULL OR (Route = 'TransdermalPatch' AND CAST(PlannedWearHours AS REAL) > 0))
        """;

    internal static void ConfigureDetails<T>(this OwnedNavigationBuilder<T, AdministrationDetails> details)
        where T : class
    {
        details.WithOwner().HasForeignKey("OwnerId");
        details.OwnsOne(d => d.Site, site =>
        {
            site.WithOwner().HasForeignKey("OwnerId");
            site.Property(s => s.Region).HasColumnName("SiteRegion").HasConversion(v => v.Value, v => new BodyRegion(v));
            site.Property(s => s.Side).HasConversion<string>();
        });
        details.OwnsOne(d => d.Gel, gel =>
        {
            gel.WithOwner().HasForeignKey("OwnerId");
            gel.Property(g => g.AreaCm2).HasColumnName("GelAreaCm2");
            gel.Property(g => g.WashAfterHours).HasColumnName("GelWashAfterHours");
            gel.Property(g => g.ProductName).HasColumnName("CoAppliedName");
            gel.Property(g => g.CoApplied).HasColumnName("CoApplied").HasConversion(v => v!.Value, v => new TopicalProduct(v));
        });
        var patch = details.OwnsOne(d => d.Patch);
        patch.WithOwner().HasForeignKey("OwnerId");
        patch.Property(p => p.ReleaseMcgPerDay).HasColumnName("PatchReleaseMcgPerDay");
        patch.Property(p => p.PlannedWearHours).HasColumnName("PlannedWearHours");
        var sublingual = details.OwnsOne(d => d.Sublingual);
        sublingual.WithOwner().HasForeignKey("OwnerId");
        sublingual.Property(s => s.DurationMinutes).HasColumnName("SublingualDurationMinutes");
    }

    internal static void ConfigureDose<T>(this OwnedNavigationBuilder<T, DoseDefinition> dose, string table)
        where T : TrackedRecord
    {
        dose.ToTable(table, t => t.HasCheckConstraint("CK_" + table + "Details", DetailConstraint));
        dose.WithOwner().HasForeignKey("OwnerId", "ProfileId").HasPrincipalKey("Id", "ProfileId");
        dose.HasKey("OwnerId");
        dose.HasOne<Medication>().WithMany().HasForeignKey(nameof(DoseDefinition.MedicationId), "ProfileId")
            .HasPrincipalKey(nameof(Medication.Id), nameof(Medication.ProfileId)).OnDelete(DeleteBehavior.Restrict);
        dose.Property(d => d.Unit).HasConversion<string>();
        dose.Property(d => d.Route).HasConversion<string>();
        dose.OwnsOne(d => d.Device).WithOwner().HasForeignKey("OwnerId");
        dose.OwnsOne(d => d.Administration).ConfigureDetails();
        dose.Navigation(d => d.Administration).IsRequired();
        dose.OwnsMany(d => d.DirectIngredients, amounts =>
        {
            amounts.ToTable(table + "Amounts");
            amounts.WithOwner().HasForeignKey("OwnerId");
            amounts.Property<int>("Position").ValueGeneratedNever();
            amounts.HasKey("OwnerId", "Position");
        });
        dose.Navigation(d => d.DirectIngredients).HasField("_amounts").UsePropertyAccessMode(PropertyAccessMode.Field);
        dose.OwnsOne(d => d.Formulation).ConfigureFormulation(table);
    }

    internal static void ConfigureFormulation<T>(this OwnedNavigationBuilder<T, CompoundInfo> form, string table)
        where T : class
    {
        form.ToTable(table + "Formulations");
        form.WithOwner().HasForeignKey("OwnerId");
        form.Property(f => f.Form).HasConversion(v => v!.Value, v => new PreparationForm(v));
        form.Property(f => f.Vehicle).HasConversion(v => v!.Value, v => new VehicleType(v));
        form.OwnsMany(f => f.Ingredients, ingredients =>
        {
            ingredients.ToTable(table + "Ingredients");
            ingredients.WithOwner().HasForeignKey("OwnerId");
            ingredients.Property<int>("Position").ValueGeneratedNever();
            ingredients.HasKey("OwnerId", "Position");
            ingredients.Property(i => i.PerUnit).HasConversion<string>();
        });
        form.Navigation(f => f.Ingredients).HasField("_ingredients").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
