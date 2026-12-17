using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontLeadConfiguration : IEntityTypeConfiguration<StorefrontLead>
{
    public const int MaxTopicLength = 200;
    public const int MaxMessageLength = 1000;
    public const int MaxPreferredTimeLength = 100;
    public const int MaxNoteLength = 1000;

    public void Configure(EntityTypeBuilder<StorefrontLead> entity)
    {
        entity.ToTable("StorefrontLeads", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.FullName).HasMaxLength(200).IsRequired();
        entity.Property(e => e.Phone).HasMaxLength(10).IsRequired();
        entity.Property(e => e.Email).HasMaxLength(150);
        entity.Property(e => e.Topic).HasMaxLength(MaxTopicLength);
        entity.Property(e => e.Message).HasMaxLength(MaxMessageLength);
        entity.Property(e => e.PreferredTime).HasMaxLength(MaxPreferredTimeLength);
        entity.Property(e => e.Note).HasMaxLength(MaxNoteLength);
        entity.Property(e => e.CreatedIp).HasMaxLength(45);
    }
}
