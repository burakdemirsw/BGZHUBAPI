using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontCouponOfferConfiguration : IEntityTypeConfiguration<StorefrontCouponOffer>
{
    public void Configure(EntityTypeBuilder<StorefrontCouponOffer> entity)
    {
        entity.ToTable("StorefrontCouponOffers", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Code).HasMaxLength(50).IsRequired();
        entity.Property(e => e.DiscountType).HasMaxLength(10).IsRequired();
        entity.Property(e => e.DiscountText).HasMaxLength(100).IsRequired();
        entity.Property(e => e.ReasonCode).HasMaxLength(20).IsRequired();
        entity.Property(e => e.CartTotal).HasPrecision(18, 2);
        entity.HasIndex(e => new { e.SessionId, e.Code }).IsUnique();
        entity.HasOne<StorefrontChatSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Cascade);
    }
}
