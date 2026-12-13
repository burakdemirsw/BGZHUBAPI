using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontSmsMessageConfiguration : IEntityTypeConfiguration<StorefrontSmsMessage>
{
    public const int MaxMessageLength = 1000;
    public const int MaxProviderMessageIdLength = 100;
    public const int MaxErrorMessageLength = 500;

    public void Configure(EntityTypeBuilder<StorefrontSmsMessage> entity)
    {
        entity.ToTable("StorefrontSmsMessages", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.SmsType).HasMaxLength(30).IsRequired();
        entity.Property(e => e.Phone).HasMaxLength(10).IsRequired();
        entity.Property(e => e.Message).HasMaxLength(MaxMessageLength);
        entity.Property(e => e.ProviderCode).HasMaxLength(50);
        entity.Property(e => e.ProviderMessageId).HasMaxLength(MaxProviderMessageIdLength);
        entity.Property(e => e.ErrorMessage).HasMaxLength(MaxErrorMessageLength);
    }
}
