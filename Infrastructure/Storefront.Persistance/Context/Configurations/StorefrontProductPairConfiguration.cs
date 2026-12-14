using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontProductPairConfiguration : IEntityTypeConfiguration<StorefrontProductPair>
{
    public const int MaxProductIdLength = 50;

    public void Configure(EntityTypeBuilder<StorefrontProductPair> entity)
    {
        entity.ToTable("StorefrontProductPairs", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ExternalProductId).HasMaxLength(MaxProductIdLength).IsRequired();
        entity.Property(e => e.RelatedExternalProductId).HasMaxLength(MaxProductIdLength).IsRequired();
        entity.HasIndex(e => new { e.CompanyExtensionId, e.ExternalProductId, e.RelatedExternalProductId }).IsUnique();
    }
}
