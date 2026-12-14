using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontOrderCancellationConfiguration : IEntityTypeConfiguration<StorefrontOrderCancellation>
{
    public const int MaxNameLength = 150;
    public const int MaxProductSummaryLength = 1000;

    public void Configure(EntityTypeBuilder<StorefrontOrderCancellation> entity)
    {
        entity.ToTable("StorefrontOrderCancellations", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.OrderNumber).HasMaxLength(50).IsRequired();
        entity.Property(e => e.Phone).HasMaxLength(10).IsRequired();
        entity.Property(e => e.CustomerName).HasMaxLength(MaxNameLength);
        entity.Property(e => e.PaymentMethodName).HasMaxLength(MaxNameLength);
        entity.Property(e => e.OrderTotal).HasPrecision(18, 2);
        entity.Property(e => e.ProductSummary).HasMaxLength(MaxProductSummaryLength);
    }
}
