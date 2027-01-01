using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Encryption.Configurations;

internal static class ProfileOwnership
{
    internal const string ProfileId = nameof(Medication.ProfileId);
    internal const string MarkerScopeId = "MarkerScopeId";
    internal const string JournalProfileId = "JournalProfileId";
    internal const string SharedScope = "00000000-0000-0000-0000-000000000000";

    internal static void HasProfile<TEntity>(this EntityTypeBuilder<TEntity> builder) where TEntity : TrackedRecord
    {
        builder.Property(ProfileId).ValueGeneratedNever();
        builder.HasOne<Profile>().WithMany().HasForeignKey(ProfileId).OnDelete(DeleteBehavior.Restrict);
    }

    internal static void HasScopedMarker<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : TrackedRecord
    {
        builder.Property<Guid>(MarkerScopeId);
        builder.HasOne<LabMarker>().WithMany().HasForeignKey(nameof(LabItem.MarkerId), MarkerScopeId)
            .HasPrincipalKey(nameof(LabMarker.Id), MarkerScopeId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(table => table.HasCheckConstraint("CK_MarkerScope",
            $"{MarkerScopeId} = '{SharedScope}' OR {MarkerScopeId} = {ProfileId}"));
    }
}
