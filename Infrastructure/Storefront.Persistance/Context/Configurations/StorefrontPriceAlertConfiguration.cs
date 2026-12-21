using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontPriceAlertConfiguration : IEntityTypeConfiguration<StorefrontPriceAlert>
{
    public void Configure(EntityTypeBuilder<StorefrontPriceAlert> entity)
    {
        entity.ToTable("StorefrontPriceAlerts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Phone).HasMaxLength(10);
        entity.Property(e => e.Email).HasMaxLength(150);
        entity.Property(e => e.ExternalProductId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ProductName).HasMaxLength(300).IsRequired();
        entity.Property(e => e.BasePrice).HasPrecision(18, 2);
        entity.Property(e => e.SentPrice).HasPrecision(18, 2);
        entity.Property(e => e.CurrencyCode).HasMaxLength(10).IsRequired();
        entity.Property(e => e.ErrorMessage).HasMaxLength(500);
    }
}
