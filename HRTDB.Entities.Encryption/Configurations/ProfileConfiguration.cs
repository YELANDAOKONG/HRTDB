using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Encryption.Configurations;

internal sealed class ProfileConfiguration : IEntityTypeConfiguration<Profile>
{
    public void Configure(EntityTypeBuilder<Profile> builder)
    {
        builder.ToTable("Profiles", table => table.HasCheckConstraint("CK_ProfileId",
            $"Id <> '{ProfileOwnership.SharedScope}'"));
        builder.HasKey(p => p.Id);

        builder.Property(p => p.DisplayName)
               .HasMaxLength(256);

        builder.Property(p => p.Agab)
               .HasConversion<string>()
               .HasMaxLength(64);

        builder.Property(p => p.HrtType)
               .HasConversion<string>()
               .HasMaxLength(64);

        builder.Property(p => p.Height)
               .HasPrecision(8, 2);

        builder.Property(p => p.HeightUnit)
               .HasConversion<string>()
               .HasMaxLength(64);

        builder.Property(p => p.Weight)
               .HasPrecision(8, 2);

        builder.Property(p => p.WeightUnit)
               .HasConversion<string>()
               .HasMaxLength(64);

        builder.Property(p => p.Notes)
               .HasMaxLength(4096);
    }
}
