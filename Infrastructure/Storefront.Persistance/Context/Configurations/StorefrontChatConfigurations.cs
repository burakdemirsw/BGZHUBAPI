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
        entity.Property(e => e.OperatorRequestReason).HasMaxLength(300);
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
        entity.Property(e => e.OperatorReaction).HasMaxLength(16);
        entity.Property(e => e.VisitorReaction).HasMaxLength(16);
    }
}

internal sealed class StorefrontChatLabelConfiguration : IEntityTypeConfiguration<StorefrontChatLabel>
{
    public void Configure(EntityTypeBuilder<StorefrontChatLabel> entity)
    {
        entity.ToTable("StorefrontChatLabels", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Name).HasMaxLength(40).IsRequired();
    }
}

internal sealed class StorefrontChatSessionLabelConfiguration : IEntityTypeConfiguration<StorefrontChatSessionLabel>
{
    public void Configure(EntityTypeBuilder<StorefrontChatSessionLabel> entity)
    {
        entity.ToTable("StorefrontChatSessionLabels", "dbo");
        entity.HasKey(e => e.Id);
        entity.HasOne<StorefrontChatSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<StorefrontChatLabel>().WithMany().HasForeignKey(e => e.LabelId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class StorefrontBlockedPhoneConfiguration : IEntityTypeConfiguration<StorefrontBlockedPhone>
{
    public void Configure(EntityTypeBuilder<StorefrontBlockedPhone> entity)
    {
        entity.ToTable("StorefrontBlockedPhones", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Phone).HasMaxLength(20).IsRequired();
        entity.Property(e => e.Note).HasMaxLength(200);
        entity.HasIndex(e => new { e.CompanyId, e.Phone }).IsUnique();
    }
}

internal sealed class StorefrontQuickReplyConfiguration : IEntityTypeConfiguration<StorefrontQuickReply>
{
    public void Configure(EntityTypeBuilder<StorefrontQuickReply> entity)
    {
        entity.ToTable("StorefrontQuickReplies", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Title).HasMaxLength(100).IsRequired();
        entity.Property(e => e.ShortCode).HasMaxLength(30).IsRequired();
        entity.Property(e => e.Content).HasMaxLength(2000).IsRequired();
    }
}
