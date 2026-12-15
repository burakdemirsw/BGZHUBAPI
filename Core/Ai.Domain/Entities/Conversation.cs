using System;
using System.Collections.Generic;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    public class Conversation : BaseEntity
    {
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
        public int TotalUsedTokens { get; set; }
        public int TotalPromptTokens { get; set; }
        public int TotalCompletionTokens { get; set; }

        /// <summary>Kullanıcının verdiği ad; boşsa sohbet ilk soruyla (müşteri sohbetinde müşterinin adıyla) anılır.</summary>
        public string? Title { get; set; }

        /// <summary>
        /// Sohbetin bağlı olduğu müşteri kaydının uygulaması ve kimliği (ör. Sohbetler ekranındaki site sohbeti); AI Sohbet
        /// ekranında açılan sohbette boştur. Kayıt başına tek AI sohbeti vardır; bağlı sohbet yalnız okur.
        /// </summary>
        public string? SourceAppCode { get; set; }
        public Guid? SourceRecordId { get; set; }

        // Navigation
        public virtual Company Company { get; set; }
        public virtual ConversationType ConversationType { get; set; }
        public virtual Message? LastMessage { get; set; }
        public virtual ICollection<Message>? Messages { get; set; }
    }
}
