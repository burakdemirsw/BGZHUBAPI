using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontOrderCheckConfiguration : IEntityTypeConfiguration<StorefrontOrderCheck>
{
    public const int MaxErrorMessageLength = 500;

    public void Configure(EntityTypeBuilder<StorefrontOrderCheck> entity)
    {
        entity.ToTable("StorefrontOrderChecks", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.OrderNumber).HasMaxLength(StorefrontAttributedOrderConfiguration.MaxOrderNumberLength);
        entity.Property(e => e.ExternalOrderId).HasMaxLength(StorefrontAttributedOrderConfiguration.MaxOrderNumberLength);
        entity.Property(e => e.ExternalMemberId).HasMaxLength(StorefrontAttributedOrderConfiguration.MaxOrderNumberLength);
        entity.Property(e => e.ErrorMessage).HasMaxLength(MaxErrorMessageLength);
        entity.HasIndex(e => new { e.CompanyExtensionId, e.OrderNumber }).IsUnique();
        entity.HasIndex(e => e.NextCheckDate);
    }
}
