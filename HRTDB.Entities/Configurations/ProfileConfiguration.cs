using HRTDB.Domain.Enums;
using HRTDB.Entities.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRTDB.Entities.Configurations;

internal sealed class ProfileConfiguration : IEntityTypeConfiguration<Profile>
{
    public void Configure(EntityTypeBuilder<Profile> builder)
    {
        builder.ToTable("Profiles");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.DisplayName)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(p => p.Agab)
               .HasConversion<string>()
               .HasMaxLength(50);

        builder.Property(p => p.HrtType)
               .HasConversion<string>()
               .HasMaxLength(50);

        builder.Property(p => p.Notes)
               .HasMaxLength(2000);
    }
}
