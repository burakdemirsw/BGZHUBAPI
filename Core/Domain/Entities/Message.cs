using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Message : BaseEntity
    {
        public Guid? ConversationId { get; set; }
        public string? PlatformMessageId { get; set; }
        public string? MessageContent { get; set; }
        public string? File { get; set; }
        public string? FileType { get; set; }
        public string? StoryUrl { get; set; }
        public string? Source { get; set; }
        public bool IsRead { get; set; }
        public Guid? CreatedUserId { get; set; }

        // Navigation
        public virtual Conversation? Conversation { get; set; }
        public virtual User? CreatedUser { get; set; }
    }
}
