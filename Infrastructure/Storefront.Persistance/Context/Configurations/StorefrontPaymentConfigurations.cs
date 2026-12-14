using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontPaymentConfiguration : IEntityTypeConfiguration<StorefrontPayment>
{
    public void Configure(EntityTypeBuilder<StorefrontPayment> entity)
    {
        entity.ToTable("StorefrontPayments", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ProviderCode).HasMaxLength(20).IsRequired();
        entity.Property(e => e.Amount).HasPrecision(18, 2);
        entity.Property(e => e.CurrencyCode).HasMaxLength(3).IsRequired();
        entity.Property(e => e.ConfirmationKey).HasMaxLength(64).IsRequired();
        entity.Property(e => e.FormUrl).HasMaxLength(500);
        entity.Property(e => e.PaidAmount).HasPrecision(18, 2);
        entity.Property(e => e.ErrorMessage).HasMaxLength(500);
        entity.HasOne<StorefrontChatSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontOrder>().WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
