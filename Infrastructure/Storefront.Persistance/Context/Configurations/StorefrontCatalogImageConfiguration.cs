using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontCatalogImageConfiguration : IEntityTypeConfiguration<StorefrontCatalogImage>
{
    public void Configure(EntityTypeBuilder<StorefrontCatalogImage> entity)
    {
        entity.ToTable("StorefrontCatalogImages", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalProductId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ImageUrl).HasMaxLength(500).IsRequired();
        entity.Property(e => e.SmallImageUrl).HasMaxLength(500);
        entity.Property(e => e.ModelVersion).HasMaxLength(50);
        entity.Property(e => e.LastErrorMessage).HasMaxLength(500);
        entity.HasIndex(e => new { e.CompanyExtensionId, e.ExternalProductId, e.ImageUrl }).IsUnique();
    }
}
