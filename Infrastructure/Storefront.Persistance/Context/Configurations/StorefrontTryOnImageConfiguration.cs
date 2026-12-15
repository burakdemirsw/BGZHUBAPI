using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontTryOnImageConfiguration : IEntityTypeConfiguration<StorefrontTryOnImage>
{
    public void Configure(EntityTypeBuilder<StorefrontTryOnImage> entity)
    {
        entity.ToTable("StorefrontTryOnImages", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalProductId).HasMaxLength(50).IsRequired();
        entity.Property(e => e.ImageUrl).HasMaxLength(1000);
        entity.HasIndex(e => new { e.CompanyId, e.CreatedDate });
        entity.HasIndex(e => new { e.SessionId, e.StatusCode });
    }
}
