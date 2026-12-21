using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontStockAlertConfiguration : IEntityTypeConfiguration<StorefrontStockAlert>
{
    public void Configure(EntityTypeBuilder<StorefrontStockAlert> entity)
    {
        entity.ToTable("StorefrontStockAlerts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Phone).HasMaxLength(10);
        entity.Property(e => e.Email).HasMaxLength(150);
        entity.Property(e => e.ExternalProductId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ExternalVariantId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ProductName).HasMaxLength(300).IsRequired();
        entity.Property(e => e.VariantLabel).HasMaxLength(200);
        entity.Property(e => e.ErrorMessage).HasMaxLength(500);
    }
}
