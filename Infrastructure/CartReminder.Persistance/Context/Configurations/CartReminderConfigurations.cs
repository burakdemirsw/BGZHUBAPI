using CartReminder.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CartReminder.Persistance.Context.Configurations;

// Kolon boyları Migrations/CartReminder/2026-12-17/AddCartReminder.sql ile aynıdır; biri değişirse diğeri de değişir.

internal sealed class CartReminderSettingConfiguration : IEntityTypeConfiguration<CartReminderSetting>
{
    public void Configure(EntityTypeBuilder<CartReminderSetting> entity)
    {
        entity.ToTable("CartReminderSettings", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.SendStart).HasColumnType("time(0)");
        entity.Property(e => e.SendEnd).HasColumnType("time(0)");
        entity.Property(e => e.MinimumOrderAmount).HasPrecision(18, 2);
        entity.Property(e => e.Template).HasMaxLength(1000).IsRequired();
        entity.Property(e => e.VoucherTemplate).HasMaxLength(1000).IsRequired();
        entity.Property(e => e.StoreUrl).HasMaxLength(300);
        entity.HasIndex(e => e.CompanyId).IsUnique();
    }
}

internal sealed class CartReminderVoucherSettingConfiguration : IEntityTypeConfiguration<CartReminderVoucherSetting>
{
    public void Configure(EntityTypeBuilder<CartReminderVoucherSetting> entity)
    {
        entity.ToTable("CartReminderVoucherSettings", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.DiscountType).HasMaxLength(20).IsRequired();
        entity.Property(e => e.DiscountValue).HasPrecision(18, 2);
        entity.Property(e => e.MinimumAmount).HasPrecision(18, 2);
        entity.Property(e => e.CodePrefix).HasMaxLength(10).IsRequired();
        entity.Property(e => e.CategoryCode).HasMaxLength(50);
        entity.Property(e => e.CategoryName).HasMaxLength(300);
        entity.Property(e => e.BrandCode).HasMaxLength(50);
        entity.Property(e => e.BrandName).HasMaxLength(300);
        entity.HasIndex(e => e.CompanyId).IsUnique();
    }
}

internal sealed class CartReminderMessageConfiguration : IEntityTypeConfiguration<CartReminderMessage>
{
    public void Configure(EntityTypeBuilder<CartReminderMessage> entity)
    {
        entity.ToTable("CartReminderMessages", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.OrderNumber).HasMaxLength(100).IsRequired();
        // Migrations/CartReminder/2026-12-17/AddCartReminderDisplayNumber.sql
        entity.Property(e => e.DisplayNumber).HasMaxLength(100);
        entity.Property(e => e.OrderAmount).HasPrecision(18, 2);
        entity.Property(e => e.CurrencyCode).HasMaxLength(10);
        entity.Property(e => e.CustomerCode).HasMaxLength(50);
        entity.Property(e => e.CustomerName).HasMaxLength(200);
        entity.Property(e => e.PhoneNumber).HasMaxLength(20);
        entity.Property(e => e.Message).HasMaxLength(1000);
        entity.Property(e => e.SmsProviderCode).HasMaxLength(50);
        entity.Property(e => e.ReasonCode).HasMaxLength(50);
        entity.Property(e => e.ReasonMessage).HasMaxLength(1000);
        entity.Property(e => e.ProviderMessageId).HasMaxLength(100);
        entity.Property(e => e.VoucherCode).HasMaxLength(50);
        entity.Property(e => e.VoucherDiscountType).HasMaxLength(20);
        entity.Property(e => e.VoucherDiscountValue).HasPrecision(18, 2);
        entity.Property(e => e.VoucherMinimumAmount).HasPrecision(18, 2);
        entity.Property(e => e.VoucherError).HasMaxLength(1000);
        // Bir siparişe yalnız bir SMS.
        entity.HasIndex(e => new { e.SourceCompanyExtensionId, e.OrderNumber }).IsUnique();
        entity.HasIndex(e => new { e.CompanyId, e.CreatedDate });
        entity.HasIndex(e => new { e.CompanyId, e.PhoneNumber });
    }
}

internal sealed class CartReminderSyncStateConfiguration : IEntityTypeConfiguration<CartReminderSyncState>
{
    public void Configure(EntityTypeBuilder<CartReminderSyncState> entity)
    {
        entity.ToTable("CartReminderSyncStates", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.LastErrorMessage).HasMaxLength(1000);
        entity.HasIndex(e => e.SourceCompanyExtensionId).IsUnique();
    }
}
