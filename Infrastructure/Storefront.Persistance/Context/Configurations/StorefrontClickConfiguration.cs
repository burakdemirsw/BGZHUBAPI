using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontClickConfiguration : IEntityTypeConfiguration<StorefrontClick>
{
    public void Configure(EntityTypeBuilder<StorefrontClick> entity)
    {
        entity.ToTable("StorefrontClicks", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ClickType).HasMaxLength(20).IsRequired();
        entity.Property(e => e.Placement).HasMaxLength(20).IsRequired();
        entity.Property(e => e.Label).HasMaxLength(60);
        entity.Property(e => e.Target).HasMaxLength(500);
        entity.HasIndex(e => new { e.CompanyId, e.CreatedDate });
    }
}
