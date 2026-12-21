using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontWidgetConfiguration : IEntityTypeConfiguration<StorefrontWidget>
{
    public void Configure(EntityTypeBuilder<StorefrontWidget> entity)
    {
        entity.ToTable("StorefrontWidgets", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.PublicKey).HasMaxLength(64).IsRequired();
        entity.Property(e => e.AssistantMode).HasMaxLength(20).IsRequired();
        entity.Property(e => e.AllowedDomains).HasMaxLength(1000).IsRequired();
        entity.Property(e => e.Position).HasMaxLength(10).IsRequired();
        entity.Property(e => e.Title).HasMaxLength(100).IsRequired();
        entity.Property(e => e.WelcomeMessage).HasMaxLength(500);
        entity.Property(e => e.LauncherText).HasMaxLength(80);
        entity.Property(e => e.LauncherStyle).HasMaxLength(10).IsRequired();
        entity.Property(e => e.LogoUrl).HasMaxLength(500);
        entity.Property(e => e.Subtitle).HasMaxLength(40);
        entity.Property(e => e.PoweredByUrl).HasMaxLength(500);
        entity.Property(e => e.MessageFooter).HasMaxLength(200);
        entity.Property(e => e.AccentColor).HasMaxLength(7);
        entity.Property(e => e.ThemeCode).HasMaxLength(20).IsRequired();
        entity.Property(e => e.PrivacyNoticeUrl).HasMaxLength(500);
        entity.Property(e => e.BankTransferInfo).HasMaxLength(1000);
        entity.Property(e => e.OrderSourceName).HasMaxLength(50);
        entity.Property(e => e.WorkingHoursJson).HasMaxLength(1000);
        entity.Property(e => e.OutOfHoursMessage).HasMaxLength(300);
        entity.Property(e => e.OperatorWaitMessage).HasMaxLength(300);
        entity.Property(e => e.VisibilityMode).HasMaxLength(10).IsRequired();
        entity.Property(e => e.OrderCancelMode).HasMaxLength(20).IsRequired();
        entity.Property(e => e.ProductAlertChannel).HasMaxLength(10).IsRequired();
        entity.Property(e => e.OrderStatusVerifyMethod).HasMaxLength(10).IsRequired();
        entity.Property(e => e.OrderCancelStatusCodes).HasMaxLength(400);
        entity.Property(e => e.MaxAiCostPerChat).HasPrecision(9, 2);
        entity.Property(e => e.CouponCode).HasMaxLength(50);
        entity.Property(e => e.CouponDiscountType).HasMaxLength(10);
        entity.Property(e => e.CouponMinCartTotal).HasPrecision(18, 2);
        entity.Property(e => e.ShippingFee).HasPrecision(18, 2);
        entity.Property(e => e.FreeShippingMinTotal).HasPrecision(18, 2);
        entity.HasIndex(e => e.PublicKey).IsUnique();
        entity.HasIndex(e => e.CompanyId).IsUnique();
    }
}

internal sealed class StorefrontPaymentMethodConfiguration : IEntityTypeConfiguration<StorefrontPaymentMethod>
{
    public void Configure(EntityTypeBuilder<StorefrontPaymentMethod> entity)
    {
        entity.ToTable("StorefrontPaymentMethods", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Code).HasMaxLength(30).IsRequired();
        entity.Property(e => e.Description).HasMaxLength(100).IsRequired();
        entity.HasIndex(e => e.Code).IsUnique();
    }
}

internal sealed class StorefrontPaymentMethodMappingConfiguration : IEntityTypeConfiguration<StorefrontPaymentMethodMapping>
{
    public void Configure(EntityTypeBuilder<StorefrontPaymentMethodMapping> entity)
    {
        entity.ToTable("StorefrontPaymentMethodMappings", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.PaymentMethodCode).HasMaxLength(30).IsRequired();
        entity.Property(e => e.MaxOrderAmount).HasPrecision(18, 2);
        entity.Property(e => e.FeeTiersJson).HasMaxLength(1000);
        entity.HasIndex(e => new { e.CompanyExtensionId, e.PaymentMethodCode }).IsUnique();
    }
}
