using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontPaymentAccountConfiguration : IEntityTypeConfiguration<StorefrontPaymentAccount>
{
    public void Configure(EntityTypeBuilder<StorefrontPaymentAccount> entity)
    {
        entity.ToTable("StorefrontPaymentAccounts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ProviderCode).HasMaxLength(20).IsRequired();
        entity.Property(e => e.MerchantId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.MerchantKey).HasMaxLength(100).IsRequired();
        entity.Property(e => e.MerchantSalt).HasMaxLength(100).IsRequired();
        entity.HasIndex(e => new { e.CompanyId, e.ProviderCode }).IsUnique();
    }
}

internal sealed class StorefrontPaymentConfiguration : IEntityTypeConfiguration<StorefrontPayment>
{
    public void Configure(EntityTypeBuilder<StorefrontPayment> entity)
    {
        entity.ToTable("StorefrontPayments", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ProviderCode).HasMaxLength(20).IsRequired();
        entity.Property(e => e.Amount).HasPrecision(18, 2);
        entity.Property(e => e.CurrencyCode).HasMaxLength(3).IsRequired();
        // Aynı ödemenin bildirimi, dönüş sayfası ve zamanlanmış iş aynı anda gelebilir; sonucu yalnız biri işler.
        entity.Property(e => e.StatusCode).IsConcurrencyToken();
        entity.Property(e => e.ConfirmationKey).HasMaxLength(64).IsRequired();
        entity.Property(e => e.FormUrl).HasMaxLength(500);
        entity.Property(e => e.PaidAmount).HasPrecision(18, 2);
        entity.Property(e => e.ErrorMessage).HasMaxLength(500);
        entity.HasOne<StorefrontChatSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontOrder>().WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
