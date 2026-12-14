using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderSms.Domain.Entities;

namespace OrderSms.Persistance.Context.Configurations;

// Kolon boyları Migrations/OrderSms/2026-12-12/CreateOrderSmsTables.sql ile aynıdır; biri değişirse diğeri de değişir.

internal sealed class OrderSmsProviderStatusConfiguration : IEntityTypeConfiguration<OrderSmsProviderStatus>
{
    public void Configure(EntityTypeBuilder<OrderSmsProviderStatus> entity)
    {
        entity.ToTable("OrderSmsProviderStatuses", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ProviderCode).HasMaxLength(50).IsRequired();
        entity.Property(e => e.StatusCode).HasMaxLength(50).IsRequired();
        entity.Property(e => e.StatusName).HasMaxLength(100).IsRequired();
        entity.Property(e => e.Description).HasMaxLength(300);
        entity.Property(e => e.DefaultTemplate).HasMaxLength(1000).IsRequired();
        entity.HasIndex(e => new { e.ProviderCode, e.StatusCode }).IsUnique();
    }
}

internal sealed class OrderSmsSettingConfiguration : IEntityTypeConfiguration<OrderSmsSetting>
{
    public void Configure(EntityTypeBuilder<OrderSmsSetting> entity)
    {
        entity.ToTable("OrderSmsSettings", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.QuietHoursStart).HasColumnType("time(0)");
        entity.Property(e => e.QuietHoursEnd).HasColumnType("time(0)");
        entity.HasIndex(e => e.CompanyId).IsUnique();
    }
}

internal sealed class OrderSmsTemplateConfiguration : IEntityTypeConfiguration<OrderSmsTemplate>
{
    public void Configure(EntityTypeBuilder<OrderSmsTemplate> entity)
    {
        entity.ToTable("OrderSmsTemplates", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ProviderStatusCode).HasMaxLength(50).IsRequired();
        entity.Property(e => e.Template).HasMaxLength(1000).IsRequired();
        entity.HasIndex(e => new { e.SourceCompanyExtensionId, e.ProviderStatusCode }).IsUnique();
        entity.HasIndex(e => e.CompanyId);
    }
}

internal sealed class OrderSmsCargoMappingConfiguration : IEntityTypeConfiguration<OrderSmsCargoMapping>
{
    public void Configure(EntityTypeBuilder<OrderSmsCargoMapping> entity)
    {
        entity.ToTable("OrderSmsCargoMappings", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalCargoCode).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ExternalCargoName).HasMaxLength(150).IsRequired();
        entity.Property(e => e.TrackingUrlTemplate).HasMaxLength(500);
        entity.HasIndex(e => new { e.SourceCompanyExtensionId, e.ExternalCargoCode }).IsUnique();
    }
}

// Migrations/OrderSms/2026-12-12/AddOrderSmsChannels.sql
internal sealed class OrderSmsProviderChannelConfiguration : IEntityTypeConfiguration<OrderSmsProviderChannel>
{
    public void Configure(EntityTypeBuilder<OrderSmsProviderChannel> entity)
    {
        entity.ToTable("OrderSmsProviderChannels", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ProviderCode).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ChannelKey).HasMaxLength(100).IsRequired();
        entity.Property(e => e.ChannelName).HasMaxLength(100).IsRequired();
        entity.HasIndex(e => new { e.ProviderCode, e.ChannelKey }).IsUnique();
    }
}

internal sealed class OrderSmsChannelSettingConfiguration : IEntityTypeConfiguration<OrderSmsChannelSetting>
{
    public void Configure(EntityTypeBuilder<OrderSmsChannelSetting> entity)
    {
        entity.ToTable("OrderSmsChannelSettings", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ChannelKey).HasMaxLength(100).IsRequired();
        entity.Property(e => e.ChannelName).HasMaxLength(100).IsRequired();
        entity.HasIndex(e => new { e.SourceCompanyExtensionId, e.ChannelKey }).IsUnique();
    }
}

internal sealed class OrderSmsSyncStateConfiguration : IEntityTypeConfiguration<OrderSmsSyncState>
{
    public void Configure(EntityTypeBuilder<OrderSmsSyncState> entity)
    {
        entity.ToTable("OrderSmsSyncStates", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.LastErrorMessage).HasMaxLength(1000);
        entity.HasIndex(e => e.SourceCompanyExtensionId).IsUnique();
    }
}

internal sealed class OrderSmsMessageConfiguration : IEntityTypeConfiguration<OrderSmsMessage>
{
    public void Configure(EntityTypeBuilder<OrderSmsMessage> entity)
    {
        entity.ToTable("OrderSmsMessages", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.OrderNumber).HasMaxLength(100).IsRequired();
        entity.Property(e => e.ExternalOrderId).HasMaxLength(50);
        entity.Property(e => e.ProviderStatusCode).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ProviderStatusName).HasMaxLength(100);
        entity.Property(e => e.ChannelKey).HasMaxLength(100);
        entity.Property(e => e.CustomerName).HasMaxLength(200);
        entity.Property(e => e.PhoneNumber).HasMaxLength(20);
        entity.Property(e => e.Message).HasMaxLength(1000);
        entity.Property(e => e.SmsProviderCode).HasMaxLength(50);
        entity.Property(e => e.ProviderMessageId).HasMaxLength(100);
        entity.Property(e => e.ErrorCode).HasMaxLength(50);
        entity.Property(e => e.ErrorMessage).HasMaxLength(1000);
        entity.HasIndex(e => new { e.SourceCompanyExtensionId, e.OrderNumber, e.ProviderStatusCode }).IsUnique();
        entity.HasIndex(e => new { e.CompanyId, e.CreatedDate });
        entity.HasIndex(e => new { e.CompanyId, e.StatusCode });
    }
}

internal sealed class OrderSmsWebhookEventConfiguration : IEntityTypeConfiguration<OrderSmsWebhookEvent>
{
    public void Configure(EntityTypeBuilder<OrderSmsWebhookEvent> entity)
    {
        entity.ToTable("OrderSmsWebhookEvents", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ProviderCode).HasMaxLength(50).IsRequired();
        entity.Property(e => e.OrderNumber).HasMaxLength(100).IsRequired();
        entity.Property(e => e.ExternalOrderId).HasMaxLength(50);
        entity.Property(e => e.ProviderStatusCode).HasMaxLength(50).IsRequired();
        entity.Property(e => e.Payload).HasMaxLength(2000);
        entity.Property(e => e.ResultMessage).HasMaxLength(500);
        entity.HasIndex(e => new { e.CompanyId, e.StatusCode });
        entity.HasIndex(e => new { e.SourceCompanyExtensionId, e.CreatedDate });
        entity.HasIndex(e => e.CreatedDate);
    }
}
