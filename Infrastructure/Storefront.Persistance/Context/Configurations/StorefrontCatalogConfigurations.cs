using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontCatalogProductConfiguration : IEntityTypeConfiguration<StorefrontCatalogProduct>
{
    public void Configure(EntityTypeBuilder<StorefrontCatalogProduct> entity)
    {
        entity.ToTable("StorefrontCatalogProducts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalProductId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.Name).HasMaxLength(300).IsRequired();
        entity.Property(e => e.Brand).HasMaxLength(150);
        entity.Property(e => e.Category).HasMaxLength(200);
        entity.Property(e => e.ProductUrl).HasMaxLength(500);
        entity.Property(e => e.ImageUrl).HasMaxLength(500);
        entity.Property(e => e.MinPrice).HasPrecision(18, 2);
        entity.Property(e => e.CurrencyCode).HasMaxLength(3);
        entity.Property(e => e.TotalStock).HasPrecision(18, 2);
        entity.Property(e => e.SearchText).HasMaxLength(1000).IsRequired();
        entity.HasIndex(e => new { e.CompanyExtensionId, e.ExternalProductId }).IsUnique();
    }
}

internal sealed class StorefrontCatalogSyncStateConfiguration : IEntityTypeConfiguration<StorefrontCatalogSyncState>
{
    public void Configure(EntityTypeBuilder<StorefrontCatalogSyncState> entity)
    {
        entity.ToTable("StorefrontCatalogSyncStates", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.LastErrorMessage).HasMaxLength(1000);
        entity.HasIndex(e => e.CompanyExtensionId).IsUnique();
    }
}

internal sealed class StorefrontKnowledgeEntryConfiguration : IEntityTypeConfiguration<StorefrontKnowledgeEntry>
{
    public void Configure(EntityTypeBuilder<StorefrontKnowledgeEntry> entity)
    {
        entity.ToTable("StorefrontKnowledgeEntries", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Title).HasMaxLength(150).IsRequired();
        entity.Property(e => e.Content).HasMaxLength(4000).IsRequired();
    }
}
