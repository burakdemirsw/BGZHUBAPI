using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Conversation : BaseEntity
    {
        public Guid UserIntegrationUserSocialMediaAccountId { get; set; }
        public Guid CustomerId { get; set; }
        public Guid CompanyId { get; set; }
        public Guid ConversationTypeId { get; set; }
        public Guid? LastMessageId { get; set; }
        public DateTime? LastMessageDate { get; set; }
        public bool IsFavorite { get; set; }
        public bool IsBlocked { get; set; }
        public bool IsArchived { get; set; }
        public bool IsLocked { get; set; }
        public bool IsEscalateToHuman { get; set; }
        public bool IsTest { get; set; }

        // Navigation
        public virtual UserIntegrationUserSocialMediaAccount UserIntegrationUserSocialMediaAccount { get; set; }
        public virtual Customer? Customer { get; set; }
        public virtual Company Company { get; set; }
        public virtual ConversationType ConversationType { get; set; }
        public virtual Message? LastMessage { get; set; }
        public virtual ICollection<Message>? Messages { get; set; }
    }
}
