using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontAttributedOrderConfiguration : IEntityTypeConfiguration<StorefrontAttributedOrder>
{
    public const int MaxOrderNumberLength = 64;
    public const int MaxCurrencyLength = 3;

    public void Configure(EntityTypeBuilder<StorefrontAttributedOrder> entity)
    {
        entity.ToTable("StorefrontAttributedOrders", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.MatchType).HasMaxLength(16).IsUnicode(false);
        entity.Property(e => e.OrderNumber).HasMaxLength(MaxOrderNumberLength);
        entity.Property(e => e.ExternalOrderId).HasMaxLength(MaxOrderNumberLength);
        entity.Property(e => e.Amount).HasPrecision(18, 2);
        entity.Property(e => e.CurrencyCode).HasMaxLength(MaxCurrencyLength).IsUnicode(false);
        entity.HasIndex(e => new { e.CompanyId, e.OrderNumber }).IsUnique();
        entity.HasIndex(e => new { e.CompanyId, e.CreatedDate });
        entity.HasIndex(e => e.SessionId);
    }
}
