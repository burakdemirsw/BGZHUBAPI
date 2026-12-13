using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class StorefrontChatSessionConfiguration : IEntityTypeConfiguration<StorefrontChatSession>
{
    public void Configure(EntityTypeBuilder<StorefrontChatSession> entity)
    {
        entity.ToTable("StorefrontChatSessions", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.TokenHash).HasMaxLength(64).IsFixedLength().IsUnicode(false).IsRequired();
        entity.Property(e => e.Origin).HasMaxLength(200);
        entity.Property(e => e.CreatedIp).HasMaxLength(45);
        entity.Property(e => e.UserAgent).HasMaxLength(400);
        entity.Property(e => e.VisitorPhone).HasMaxLength(20);
        entity.Property(e => e.VisitorName).HasMaxLength(200);
        entity.Property(e => e.VerifiedPhone).HasMaxLength(20);
        entity.Property(e => e.PhoneCodeHash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        entity.Property(e => e.PhoneCodePhone).HasMaxLength(20);
        entity.Property(e => e.LastMessagePreview).HasMaxLength(200);
        entity.Property(e => e.RatingComment).HasMaxLength(500);
        entity.HasIndex(e => e.TokenHash).IsUnique();

        entity.HasOne(e => e.Widget).WithMany().HasForeignKey(e => e.WidgetId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<StorefrontCustomer>().WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany(e => e.Messages).WithOne(m => m.Session).HasForeignKey(m => m.SessionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class StorefrontChatMessageConfiguration : IEntityTypeConfiguration<StorefrontChatMessage>
{
    public void Configure(EntityTypeBuilder<StorefrontChatMessage> entity)
    {
        entity.ToTable("StorefrontChatMessages", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Content).HasMaxLength(4000).IsRequired();
    }
}
