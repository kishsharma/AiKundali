using KundaliEngine.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KundaliEngine.Infrastructure.Configurations;

public sealed class LocationProviderSettingConfiguration : IEntityTypeConfiguration<LocationProviderSetting>
{
    public void Configure(EntityTypeBuilder<LocationProviderSetting> entity)
    {
        entity.ToTable("LocationProviderSettings", "public");
        entity.HasKey(x => x.Id);
        entity.Property(x => x.PrimaryProviderId).HasMaxLength(40).IsRequired();
        entity.Property(x => x.UpdatedAtUtc).IsRequired();
    }
}
