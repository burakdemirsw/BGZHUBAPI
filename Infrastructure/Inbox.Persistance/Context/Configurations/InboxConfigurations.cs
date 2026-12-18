using Inbox.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inbox.Persistance.Context.Configurations;

// Kimlikler uygulamada verilir (kaynak kaydın kimliği); EF üretmesin diye ValueGeneratedNever.

public class InboxChannelConfiguration : IEntityTypeConfiguration<InboxChannel>
{
    public void Configure(EntityTypeBuilder<InboxChannel> entity)
    {
        entity.ToTable("InboxChannels", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.Property(e => e.SourceCode).HasMaxLength(30).IsRequired();
        entity.Property(e => e.ChannelCode).HasMaxLength(30).IsRequired();
        entity.Property(e => e.ExternalAccountId).HasMaxLength(100).IsRequired();
        entity.Property(e => e.DisplayName).HasMaxLength(150).IsRequired();
        entity.HasIndex(e => new { e.ChannelCode, e.ExternalAccountId }).IsUnique();
    }
}

public class InboxContactConfiguration : IEntityTypeConfiguration<InboxContact>
{
    public void Configure(EntityTypeBuilder<InboxContact> entity)
    {
        entity.ToTable("InboxContacts", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.Property(e => e.DisplayName).HasMaxLength(200);
        entity.Property(e => e.Phone).HasMaxLength(20);
    }
}

public class InboxContactIdentityConfiguration : IEntityTypeConfiguration<InboxContactIdentity>
{
    public void Configure(EntityTypeBuilder<InboxContactIdentity> entity)
    {
        entity.ToTable("InboxContactIdentities", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.Property(e => e.ExternalUserId).HasMaxLength(150).IsRequired();
        entity.HasIndex(e => new { e.ChannelId, e.ExternalUserId }).IsUnique();
        entity.HasOne(e => e.Contact).WithMany().HasForeignKey(e => e.ContactId);
    }
}

public class InboxConversationConfiguration : IEntityTypeConfiguration<InboxConversation>
{
    public void Configure(EntityTypeBuilder<InboxConversation> entity)
    {
        entity.ToTable("InboxConversations", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.Property(e => e.ExternalThreadId).HasMaxLength(150);
        entity.Property(e => e.ContactName).HasMaxLength(200);
        entity.Property(e => e.ContactPhone).HasMaxLength(20);
        entity.Property(e => e.SubjectTitle).HasMaxLength(500);
        entity.Property(e => e.SubjectImageUrl).HasMaxLength(1000);
        entity.Property(e => e.SubjectUrl).HasMaxLength(1000);
        entity.Property(e => e.LastMessagePreview).HasMaxLength(200);
        entity.HasOne(e => e.Channel).WithMany().HasForeignKey(e => e.ChannelId);
        entity.HasOne(e => e.Contact).WithMany().HasForeignKey(e => e.ContactId);
        entity.HasMany(e => e.Messages).WithOne(m => m.Conversation).HasForeignKey(m => m.ConversationId);
    }
}

public class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> entity)
    {
        entity.ToTable("InboxMessages", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.Property(e => e.ExternalMessageId).HasMaxLength(200);
        entity.Property(e => e.ErrorMessage).HasMaxLength(500);
        entity.Property(e => e.Reaction).HasMaxLength(32);
    }
}

public class InboxComplaintTypeConfiguration : IEntityTypeConfiguration<InboxComplaintType>
{
    public void Configure(EntityTypeBuilder<InboxComplaintType> entity)
    {
        entity.ToTable("InboxComplaintTypes", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
        entity.HasIndex(e => new { e.CompanyId, e.Name }).IsUnique();
    }
}

public class InboxComplaintConfiguration : IEntityTypeConfiguration<InboxComplaint>
{
    public void Configure(EntityTypeBuilder<InboxComplaint> entity)
    {
        entity.ToTable("InboxComplaints", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.Property(e => e.Description).HasMaxLength(1000).IsRequired();
        entity.HasOne(e => e.Type).WithMany().HasForeignKey(e => e.TypeId);
        entity.HasIndex(e => new { e.CompanyId, e.CreatedDate });
        entity.HasIndex(e => e.ConversationId);
    }
}

public class InboxSyncStateConfiguration : IEntityTypeConfiguration<InboxSyncState>
{
    public void Configure(EntityTypeBuilder<InboxSyncState> entity)
    {
        entity.ToTable("InboxSyncStates", "dbo");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.Property(e => e.SourceCode).HasMaxLength(30).IsRequired();
        entity.HasIndex(e => e.SourceCode).IsUnique();
    }
}
