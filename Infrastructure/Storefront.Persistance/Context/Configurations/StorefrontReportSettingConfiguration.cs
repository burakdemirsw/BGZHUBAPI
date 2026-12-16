using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontReportSettingConfiguration : IEntityTypeConfiguration<StorefrontReportSetting>
{
    public void Configure(EntityTypeBuilder<StorefrontReportSetting> entity)
    {
        entity.ToTable("StorefrontReportSettings", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.MinutesPerReply).HasPrecision(6, 2);
        entity.Property(e => e.HourlyCost).HasPrecision(12, 2);
        entity.HasIndex(e => e.CompanyId).IsUnique();
    }
}
