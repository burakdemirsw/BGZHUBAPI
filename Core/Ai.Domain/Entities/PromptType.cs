using System;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Prompt türü tanımı.
    /// Type: 'system' → AI'ya verilen temel davranış kuralları
    /// Type: 'user' → Kullanıcının gönderdiği prompt şablonları
    /// </summary>
    public class PromptType : BaseEntity
    {
        public string Type { get; set; }
        public bool IsBlocked { get; set; }
    }
}
