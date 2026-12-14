using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontCartConfiguration : IEntityTypeConfiguration<StorefrontCart>
{
    public void Configure(EntityTypeBuilder<StorefrontCart> entity)
    {
        entity.ToTable("StorefrontCarts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.CurrencyCode).HasMaxLength(3).IsRequired();
        entity.Property(e => e.PaymentMethodCode).HasMaxLength(30);
        entity.HasOne<StorefrontChatSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontCustomer>().WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontCustomerAddress>().WithMany().HasForeignKey(e => e.ShippingAddressId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontCustomerAddress>().WithMany().HasForeignKey(e => e.BillingAddressId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany(e => e.Lines).WithOne(l => l.Cart).HasForeignKey(l => l.CartId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class StorefrontCartLineConfiguration : IEntityTypeConfiguration<StorefrontCartLine>
{
    public void Configure(EntityTypeBuilder<StorefrontCartLine> entity)
    {
        entity.ToTable("StorefrontCartLines", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalProductId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ExternalVariantId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.Barcode).HasMaxLength(50);
        entity.Property(e => e.StockCode).HasMaxLength(100);
        entity.Property(e => e.ProductName).HasMaxLength(300).IsRequired();
        entity.Property(e => e.VariantDescription).HasMaxLength(200);
        entity.Property(e => e.ImageUrl).HasMaxLength(500);
        entity.Property(e => e.ProductUrl).HasMaxLength(500);
        entity.Property(e => e.UnitPrice).HasPrecision(18, 2);
        entity.HasIndex(e => new { e.CartId, e.ExternalVariantId }).IsUnique();
    }
}

internal sealed class StorefrontOrderConfiguration : IEntityTypeConfiguration<StorefrontOrder>
{
    public void Configure(EntityTypeBuilder<StorefrontOrder> entity)
    {
        entity.ToTable("StorefrontOrders", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.PaymentMethodCode).HasMaxLength(30).IsRequired();
        entity.Property(e => e.CurrencyCode).HasMaxLength(3).IsRequired();
        entity.Property(e => e.ProductTotal).HasPrecision(18, 2);
        entity.Property(e => e.ShippingTotal).HasPrecision(18, 2);
        entity.Property(e => e.PaymentFee).HasPrecision(18, 2);
        entity.Property(e => e.DiscountTotal).HasPrecision(18, 2);
        entity.Property(e => e.CouponCode).HasMaxLength(50);
        entity.Property(e => e.GrandTotal).HasPrecision(18, 2);
        entity.Property(e => e.ExternalOrderId).HasMaxLength(50);
        entity.Property(e => e.ExternalOrderNumber).HasMaxLength(50);
        entity.Property(e => e.ErrorMessage).HasMaxLength(1000);
        // Ödeme bildirimi ile müşterinin yeni onayı aynı anda gelebilir: okunduktan sonra değişen sipariş üzerine yazılmaz
        // (DbUpdateConcurrencyException).
        entity.Property(e => e.StatusCode).IsConcurrencyToken();
        entity.Property(e => e.IdempotencyKey).HasMaxLength(64).IsRequired().IsConcurrencyToken();
        entity.Property(e => e.CustomerNote).HasMaxLength(500);
        entity.Property(e => e.CreatedIp).HasMaxLength(45);
        entity.HasIndex(e => e.IdempotencyKey).IsUnique();
        entity.HasIndex(e => e.CartId).IsUnique();

        entity.HasOne<StorefrontChatSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontCart>().WithMany().HasForeignKey(e => e.CartId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontCustomer>().WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontCustomerAddress>().WithMany().HasForeignKey(e => e.ShippingAddressId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontCustomerAddress>().WithMany().HasForeignKey(e => e.BillingAddressId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany(e => e.Lines).WithOne(l => l.Order).HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class StorefrontOrderLineConfiguration : IEntityTypeConfiguration<StorefrontOrderLine>
{
    public void Configure(EntityTypeBuilder<StorefrontOrderLine> entity)
    {
        entity.ToTable("StorefrontOrderLines", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalProductId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ExternalVariantId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.Barcode).HasMaxLength(50);
        entity.Property(e => e.StockCode).HasMaxLength(100);
        entity.Property(e => e.ProductName).HasMaxLength(300).IsRequired();
        entity.Property(e => e.VariantDescription).HasMaxLength(200);
        entity.Property(e => e.UnitPrice).HasPrecision(18, 2);
        entity.Property(e => e.VatRate).HasPrecision(5, 2);
        entity.Property(e => e.LineTotal).HasPrecision(18, 2);
    }
}
