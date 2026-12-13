using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontTransferFollowUpConfiguration : IEntityTypeConfiguration<StorefrontTransferFollowUp>
{
    public void Configure(EntityTypeBuilder<StorefrontTransferFollowUp> entity)
    {
        entity.ToTable("StorefrontTransferFollowUps", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ErrorMessage).HasMaxLength(500);
        entity.HasIndex(e => e.OrderId).IsUnique();
    }
}
