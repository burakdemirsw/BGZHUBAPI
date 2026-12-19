using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Context.Configurations;

internal sealed class SocialAssistantSettingConfiguration : IEntityTypeConfiguration<SocialAssistantSetting>
{
    public void Configure(EntityTypeBuilder<SocialAssistantSetting> entity)
    {
        entity.ToTable("SocialAssistantSettings", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.SiteDomain).HasMaxLength(200);
        entity.Property(e => e.AssistantMode).IsRequired().HasMaxLength(20);
        entity.Property(e => e.MessageFooter).HasMaxLength(100);
        entity.Property(e => e.MaxAiCostPerChat).HasPrecision(12, 2);
        entity.Property(e => e.OutOfHoursMessage).HasMaxLength(300);
        entity.Property(e => e.RatingStyle).IsRequired().HasMaxLength(20);
        entity.Property(e => e.PrivacyNoticeUrl).HasMaxLength(SocialAssistantCodes.MaxPrivacyNoticeUrlLength);
        entity.HasIndex(e => e.CompanyId).IsUnique();
    }
}

internal sealed class SocialAssistantChannelConfiguration : IEntityTypeConfiguration<SocialAssistantChannel>
{
    public void Configure(EntityTypeBuilder<SocialAssistantChannel> entity)
    {
        entity.ToTable("SocialAssistantChannels", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ChannelCode).IsRequired().HasMaxLength(30);
        entity.HasIndex(e => e.CompanyExtensionId).IsUnique();
        entity.HasIndex(e => e.CompanyId);
    }
}

internal sealed class SocialAssistantConversationConfiguration : IEntityTypeConfiguration<SocialAssistantConversation>
{
    public void Configure(EntityTypeBuilder<SocialAssistantConversation> entity)
    {
        entity.ToTable("SocialAssistantConversations", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.Property(e => e.ChannelCode).IsRequired().HasMaxLength(30);
        entity.Property(e => e.LastError).HasMaxLength(500);
        entity.Property(e => e.CustomerName).HasMaxLength(100);
        entity.Property(e => e.CustomerPhone).HasMaxLength(20);
        entity.Property(e => e.VerifiedPhone).HasMaxLength(20);
        entity.Property(e => e.PhoneCodeHash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        entity.Property(e => e.PhoneCodePhone).HasMaxLength(20);
        entity.Property(e => e.CouponCode).HasMaxLength(50);
        entity.Property(e => e.OrderSummaryKey).HasMaxLength(64).IsUnicode(false);
        entity.HasIndex(e => e.CompanyId);
    }
}

internal sealed class SocialAssistantBlockedAccountConfiguration : IEntityTypeConfiguration<SocialAssistantBlockedAccount>
{
    public void Configure(EntityTypeBuilder<SocialAssistantBlockedAccount> entity)
    {
        entity.ToTable("SocialAssistantBlockedAccounts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.ChannelCode).IsRequired().HasMaxLength(30);
        entity.Property(e => e.Username).IsRequired().HasMaxLength(SocialAssistantCodes.MaxBlockedUsernameLength);
        entity.Property(e => e.Note).HasMaxLength(SocialAssistantCodes.MaxBlockedNoteLength);
        entity.HasIndex(e => new { e.CompanyId, e.ChannelCode, e.Username }).IsUnique();
    }
}
