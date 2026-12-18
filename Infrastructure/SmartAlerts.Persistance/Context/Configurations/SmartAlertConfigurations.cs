using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Persistance.Context.Configurations;

// Kolon boyları Migrations/SmartAlerts script'leriyle (2026-12-14/AddSmartAlerts.sql, 2026-12-15/AddSmartAlertBlacklist.sql,
// 2026-12-15/AddSmartAlertAutomations.sql, 2026-12-16/AddSmartAlertProductGroups.sql, 2026-12-17/AddSmartAlertAutomationDates.sql, 2026-12-19/AddSmartAlertProductVariants.sql) aynıdır; biri değişirse diğeri de değişir. Tablolarda eski okuma işinden kalan kolonlar
// (SmartAlertSources'ın sipariş okuma kolonları, SmartAlertOrders.ShipByDate / BlacklistCustomerId) boş geçilebilir ya da
// varsayılanlıdır; eşlenmez.

/// <summary>Metin kolonlarının boyları; siteden gelen metin yazılmadan önce bu boylara kısaltılır.</summary>
internal static class SmartAlertColumnLengths
{
    public const int Code = 50;
    public const int Error = 500;
    public const int OrderKey = 100;
    public const int ExternalId = 100;
    public const int ProductCode = 100;
    public const int SearchCodes = 1000;
    public const int ProductName = 300;
    public const int VariantLabel = 200;
    public const int Url = 500;
    public const int Detail = 500;
    public const int SubjectKey = 120;
    public const int AutomationName = 100;
    public const int ProductGroupName = 100;
    public const int CustomerName = 200;
    public const int Phone = 30;
    public const int Email = 200;
    public const int CustomerNote = 300;
}

internal sealed class SmartAlertAutomationConfiguration : IEntityTypeConfiguration<SmartAlertAutomation>
{
    public void Configure(EntityTypeBuilder<SmartAlertAutomation> entity)
    {
        entity.ToTable("SmartAlertAutomations", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Name).HasMaxLength(SmartAlertColumnLengths.AutomationName).IsRequired();
        entity.Property(e => e.TriggerCode).HasMaxLength(SmartAlertColumnLengths.Code).IsRequired();
        entity.HasIndex(e => e.CompanyId);
    }
}

internal sealed class SmartAlertAutomationValueConfiguration : IEntityTypeConfiguration<SmartAlertAutomationValue>
{
    public void Configure(EntityTypeBuilder<SmartAlertAutomationValue> entity)
    {
        entity.ToTable("SmartAlertAutomationValues", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ParameterKey).HasMaxLength(SmartAlertColumnLengths.Code).IsRequired();
        entity.HasOne<SmartAlertAutomation>().WithMany().HasForeignKey(e => e.AutomationId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.AutomationId, e.ParameterKey }).IsUnique();
    }
}

internal sealed class SmartAlertAutomationProductConfiguration : IEntityTypeConfiguration<SmartAlertAutomationProduct>
{
    public void Configure(EntityTypeBuilder<SmartAlertAutomationProduct> entity)
    {
        entity.ToTable("SmartAlertAutomationProducts", "dbo");
        entity.HasKey(e => e.Id);
        entity.HasOne<SmartAlertAutomation>().WithMany().HasForeignKey(e => e.AutomationId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<SmartAlertProduct>().WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        // Varyasyon silinmez (siteden kalkınca IsRemoved olur); ürünle birlikte silinen satır ürünün kaskadıyla gider.
        entity.HasOne<SmartAlertProductVariant>().WithMany().HasForeignKey(e => e.VariantId).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(e => new { e.AutomationId, e.ProductId, e.VariantId }).IsUnique();
    }
}

internal sealed class SmartAlertProductGroupConfiguration : IEntityTypeConfiguration<SmartAlertProductGroup>
{
    public void Configure(EntityTypeBuilder<SmartAlertProductGroup> entity)
    {
        entity.ToTable("SmartAlertProductGroups", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Name).HasMaxLength(SmartAlertColumnLengths.ProductGroupName).IsRequired();
        entity.HasIndex(e => new { e.CompanyId, e.Name }).IsUnique();
    }
}

internal sealed class SmartAlertProductGroupItemConfiguration : IEntityTypeConfiguration<SmartAlertProductGroupItem>
{
    public void Configure(EntityTypeBuilder<SmartAlertProductGroupItem> entity)
    {
        entity.ToTable("SmartAlertProductGroupItems", "dbo");
        entity.HasKey(e => e.Id);
        entity.HasOne<SmartAlertProductGroup>().WithMany().HasForeignKey(e => e.GroupId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<SmartAlertProduct>().WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<SmartAlertProductVariant>().WithMany().HasForeignKey(e => e.VariantId).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(e => new { e.GroupId, e.ProductId, e.VariantId }).IsUnique();
    }
}

internal sealed class SmartAlertAutomationProductGroupConfiguration : IEntityTypeConfiguration<SmartAlertAutomationProductGroup>
{
    public void Configure(EntityTypeBuilder<SmartAlertAutomationProductGroup> entity)
    {
        entity.ToTable("SmartAlertAutomationProductGroups", "dbo");
        entity.HasKey(e => e.Id);
        entity.HasOne<SmartAlertAutomation>().WithMany().HasForeignKey(e => e.AutomationId).OnDelete(DeleteBehavior.Cascade);
        // Otomasyonda kullanılan grup silinmez (servis engeller); veritabanı da engeller.
        entity.HasOne<SmartAlertProductGroup>().WithMany().HasForeignKey(e => e.GroupId).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(e => new { e.AutomationId, e.GroupId }).IsUnique();
    }
}

internal sealed class SmartAlertBlacklistCustomerConfiguration : IEntityTypeConfiguration<SmartAlertBlacklistCustomer>
{
    public void Configure(EntityTypeBuilder<SmartAlertBlacklistCustomer> entity)
    {
        entity.ToTable("SmartAlertBlacklistCustomers", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.FullName).HasMaxLength(SmartAlertColumnLengths.CustomerName).IsRequired();
        entity.Property(e => e.Phone).HasMaxLength(SmartAlertColumnLengths.Phone);
        entity.Property(e => e.Email).HasMaxLength(SmartAlertColumnLengths.Email);
        entity.Property(e => e.Note).HasMaxLength(SmartAlertColumnLengths.CustomerNote);
        entity.HasOne<SmartAlertAutomation>().WithMany().HasForeignKey(e => e.AutomationId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => e.CompanyId);
        entity.HasIndex(e => e.AutomationId);
    }
}

internal sealed class SmartAlertSettingConfiguration : IEntityTypeConfiguration<SmartAlertSetting>
{
    public void Configure(EntityTypeBuilder<SmartAlertSetting> entity)
    {
        entity.ToTable("SmartAlertSettings", "dbo");
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => e.CompanyId).IsUnique();
    }
}

internal sealed class SmartAlertSourceConfiguration : IEntityTypeConfiguration<SmartAlertSource>
{
    public void Configure(EntityTypeBuilder<SmartAlertSource> entity)
    {
        entity.ToTable("SmartAlertSources", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.LastProductError).HasMaxLength(SmartAlertColumnLengths.Error);
        entity.HasIndex(e => e.CompanyExtensionId).IsUnique();
        entity.HasIndex(e => e.CompanyId);
    }
}

internal sealed class SmartAlertOrderConfiguration : IEntityTypeConfiguration<SmartAlertOrder>
{
    public void Configure(EntityTypeBuilder<SmartAlertOrder> entity)
    {
        entity.ToTable("SmartAlertOrders", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.SourceOrderKey).HasMaxLength(SmartAlertColumnLengths.OrderKey).IsRequired();
        entity.Property(e => e.OrderNumber).HasMaxLength(SmartAlertColumnLengths.OrderKey).IsRequired();
        entity.HasMany(e => e.Lines).WithOne(l => l.Order).HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.CompanyExtensionId, e.SourceOrderKey }).IsUnique();
        entity.HasIndex(e => new { e.CompanyId, e.OrderDate });
    }
}

internal sealed class SmartAlertOrderLineConfiguration : IEntityTypeConfiguration<SmartAlertOrderLine>
{
    public void Configure(EntityTypeBuilder<SmartAlertOrderLine> entity)
    {
        entity.ToTable("SmartAlertOrderLines", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalProductId).HasMaxLength(SmartAlertColumnLengths.ExternalId);
        entity.Property(e => e.Barcode).HasMaxLength(SmartAlertColumnLengths.ProductCode);
        entity.Property(e => e.StockCode).HasMaxLength(SmartAlertColumnLengths.ProductCode);
        entity.Property(e => e.ProductName).HasMaxLength(SmartAlertColumnLengths.ProductName);
        entity.HasIndex(e => e.OrderId);
    }
}

internal sealed class SmartAlertProductConfiguration : IEntityTypeConfiguration<SmartAlertProduct>
{
    public void Configure(EntityTypeBuilder<SmartAlertProduct> entity)
    {
        entity.ToTable("SmartAlertProducts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalProductId).HasMaxLength(SmartAlertColumnLengths.ExternalId).IsRequired();
        entity.Property(e => e.Name).HasMaxLength(SmartAlertColumnLengths.ProductName).IsRequired();
        entity.Property(e => e.ProductUrl).HasMaxLength(SmartAlertColumnLengths.Url);
        entity.Property(e => e.StockCode).HasMaxLength(SmartAlertColumnLengths.ProductCode);
        entity.Property(e => e.SearchCodes).HasMaxLength(SmartAlertColumnLengths.SearchCodes);
        entity.Property(e => e.CurrencyCode).HasMaxLength(3);
        entity.Property(e => e.Price).HasPrecision(18, 2);
        entity.Property(e => e.ReferencePrice).HasPrecision(18, 2);
        entity.HasIndex(e => new { e.CompanyExtensionId, e.ExternalProductId }).IsUnique();
    }
}

internal sealed class SmartAlertProductVariantConfiguration : IEntityTypeConfiguration<SmartAlertProductVariant>
{
    public void Configure(EntityTypeBuilder<SmartAlertProductVariant> entity)
    {
        entity.ToTable("SmartAlertProductVariants", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalVariantId).HasMaxLength(SmartAlertColumnLengths.ExternalId).IsRequired();
        entity.Property(e => e.Label).HasMaxLength(SmartAlertColumnLengths.VariantLabel).IsRequired();
        entity.Property(e => e.StockCode).HasMaxLength(SmartAlertColumnLengths.ProductCode);
        entity.Property(e => e.Barcode).HasMaxLength(SmartAlertColumnLengths.ProductCode);
        entity.HasOne<SmartAlertProduct>().WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.ProductId, e.ExternalVariantId }).IsUnique();
    }
}

internal sealed class SmartAlertConfiguration : IEntityTypeConfiguration<SmartAlert>
{
    public void Configure(EntityTypeBuilder<SmartAlert> entity)
    {
        entity.ToTable("SmartAlerts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.RuleCode).HasMaxLength(SmartAlertColumnLengths.Code).IsRequired();
        entity.Property(e => e.SubjectKey).HasMaxLength(SmartAlertColumnLengths.SubjectKey).IsRequired();
        entity.Property(e => e.Title).HasMaxLength(SmartAlertColumnLengths.ProductName).IsRequired();
        entity.Property(e => e.Detail).HasMaxLength(SmartAlertColumnLengths.Detail).IsRequired();
        entity.Property(e => e.LinkUrl).HasMaxLength(SmartAlertColumnLengths.Url);
        entity.HasOne<SmartAlertAutomation>().WithMany().HasForeignKey(e => e.AutomationId).OnDelete(DeleteBehavior.SetNull);
        // Otomasyon + konu başına tek süren uyarı (UX_SmartAlerts_OpenByAutomation).
        entity.HasIndex(e => new { e.AutomationId, e.SubjectKey }).IsUnique().HasFilter("[ResolvedDate] IS NULL AND [AutomationId] IS NOT NULL");
        entity.HasIndex(e => new { e.AutomationId, e.NotifiedDate });
        entity.HasIndex(e => new { e.CompanyId, e.CreatedDate });
    }
}
