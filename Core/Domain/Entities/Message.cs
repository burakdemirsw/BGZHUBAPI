using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Message : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public Guid? AssignedUserId { get; set; }
        public Guid? ReplyUserId { get; set; }
        public string SocialMediaId { get; set; }
        public string? MessageId { get; set; }
        public int ConversationId { get; set; }
        public string ThreadId { get; set; }
        public string? MessageContent { get; set; }
        public string FromId { get; set; }
        public string? FromUsername { get; set; }
        public string FromName { get; set; }
        public string ToId { get; set; }
        public string ToName { get; set; }
        public string? File { get; set; }
        public string? FileType { get; set; }
        public string? StoryUrl { get; set; }
        public string? MessageType { get; set; }
        public bool IsRead { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Integration Application { get; set; }
        public virtual User AssignedUser { get; set; }
        public virtual User ReplyUser { get; set; }
    }
}
