using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontCartReminderConfiguration : IEntityTypeConfiguration<StorefrontCartReminder>
{
    public const int MaxErrorMessageLength = 500;

    public void Configure(EntityTypeBuilder<StorefrontCartReminder> entity)
    {
        entity.ToTable("StorefrontCartReminders", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Phone).HasMaxLength(20).IsRequired();
        entity.Property(e => e.CodeHash).HasColumnType("char(64)");
        entity.Property(e => e.ErrorMessage).HasMaxLength(MaxErrorMessageLength);
        entity.HasIndex(e => e.CartId).IsUnique();
    }
}
