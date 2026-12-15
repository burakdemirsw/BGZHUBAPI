using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Persistance.Context.Configurations;

// Kolon boyları Migrations/SmartAlerts script'leriyle (2026-12-14/AddSmartAlerts.sql, 2026-12-15/AddSmartAlertRuleProducts.sql,
// 2026-12-15/AddSmartAlertBlacklist.sql) aynıdır; biri değişirse diğeri de değişir.

/// <summary>Metin kolonlarının boyları; kanaldan gelen metin yazılmadan önce bu boylara kısaltılır.</summary>
internal static class SmartAlertColumnLengths
{
    public const int Code = 50;
    public const int Error = 500;
    public const int OrderKey = 100;
    public const int ExternalId = 100;
    public const int ProductCode = 100;
    public const int SearchCodes = 1000;
    public const int ProductName = 300;
    public const int Url = 500;
    public const int Detail = 500;
    public const int SubjectKey = 120;
    public const int CustomerName = 200;
    public const int Phone = 30;
    public const int Email = 200;
    public const int CustomerNote = 300;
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
        entity.HasIndex(e => e.CompanyId);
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
        entity.Property(e => e.LastOrderError).HasMaxLength(SmartAlertColumnLengths.Error);
        entity.Property(e => e.LastProductError).HasMaxLength(SmartAlertColumnLengths.Error);
        entity.HasIndex(e => e.CompanyExtensionId).IsUnique();
        entity.HasIndex(e => e.CompanyId);
    }
}

internal sealed class SmartAlertRuleSettingConfiguration : IEntityTypeConfiguration<SmartAlertRuleSetting>
{
    public void Configure(EntityTypeBuilder<SmartAlertRuleSetting> entity)
    {
        entity.ToTable("SmartAlertRuleSettings", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.RuleCode).HasMaxLength(SmartAlertColumnLengths.Code).IsRequired();
        entity.HasIndex(e => new { e.CompanyId, e.RuleCode }).IsUnique();
    }
}

internal sealed class SmartAlertRuleValueConfiguration : IEntityTypeConfiguration<SmartAlertRuleValue>
{
    public void Configure(EntityTypeBuilder<SmartAlertRuleValue> entity)
    {
        entity.ToTable("SmartAlertRuleValues", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.RuleCode).HasMaxLength(SmartAlertColumnLengths.Code).IsRequired();
        entity.Property(e => e.ParameterKey).HasMaxLength(SmartAlertColumnLengths.Code).IsRequired();
        entity.HasIndex(e => new { e.CompanyId, e.RuleCode, e.ParameterKey }).IsUnique();
    }
}

internal sealed class SmartAlertRuleProductConfiguration : IEntityTypeConfiguration<SmartAlertRuleProduct>
{
    public void Configure(EntityTypeBuilder<SmartAlertRuleProduct> entity)
    {
        entity.ToTable("SmartAlertRuleProducts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.RuleCode).HasMaxLength(SmartAlertColumnLengths.Code).IsRequired();
        entity.HasOne<SmartAlertProduct>().WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(e => new { e.CompanyId, e.RuleCode, e.ProductId }).IsUnique();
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
        entity.HasOne<SmartAlertBlacklistCustomer>().WithMany().HasForeignKey(e => e.BlacklistCustomerId).OnDelete(DeleteBehavior.SetNull);
        entity.HasIndex(e => new { e.CompanyExtensionId, e.SourceOrderKey }).IsUnique();
        entity.HasIndex(e => e.BlacklistCustomerId).HasFilter("[BlacklistCustomerId] IS NOT NULL");
        entity.HasIndex(e => new { e.CompanyExtensionId, e.OrderDate });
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
        entity.HasIndex(e => new { e.CompanyId, e.ProductId });
        entity.HasIndex(e => new { e.CompanyId, e.Barcode });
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
        entity.HasIndex(e => new { e.CompanyId, e.ReferencePriceDate });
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
        entity.HasIndex(e => new { e.CompanyId, e.RuleCode, e.SubjectKey }).IsUnique().HasFilter("[ResolvedDate] IS NULL");
        entity.HasIndex(e => new { e.CompanyId, e.CreatedDate });
    }
}
