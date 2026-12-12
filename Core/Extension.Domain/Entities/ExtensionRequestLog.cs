using System;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Extension (pazaryeri, website, kargo, Nebim) yazma isteklerinin log kaydı: karşı sistemde kaydı değiştiren
    /// çağrılar yazılır, listeleme / sorgulama (<see cref="ExtensionToolTypes.Read"/>) yazılmaz.
    /// </summary>
    public class ExtensionRequestLog : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid? UserId { get; set; }
        public Guid? ConversationId { get; set; }

        /// <summary>Extension kodu (ikas, trendyol, shopify, dhlcargo vb.).</summary>
        public string ProviderCode { get; set; } = string.Empty;

        /// <summary>Çalıştırılan function tool adı (ör. ikas_get_orders).</summary>
        public string ToolName { get; set; } = string.Empty;

        /// <summary>Tool'a gelen argüman JSON'u.</summary>
        public string? RequestJson { get; set; }

        /// <summary>Extension'dan dönen ham response JSON'u.</summary>
        public string? ResponseJson { get; set; }

        public bool IsSuccess { get; set; }
        public string? ErrorMessage { get; set; }

        /// <summary>Response içinden çözümlenen kayıt sayısı.</summary>
        public int? RowCount { get; set; }

        public long? DurationMs { get; set; }

        // Navigation properties
        public virtual Company Company { get; set; } = null!;
        public virtual User? User { get; set; }
        public virtual Conversation? Conversation { get; set; }
    }
}
