using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Şirketin Claude'daki (Anthropic) çalışma alanı, şirket başına tek satır. Anthropic API'den anahtar açtırmaz; şirketin
    /// istekleri kuruluş anahtarıyla, bu alanın adına gider ve harcama Claude'da alan bazında ayrılır. Satır yoksa ya da
    /// kapalıysa ortak Claude anahtarı (AiProviderSettings) kullanılır.
    /// </summary>
    public class CompanyClaudeWorkspace : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>Çalışma alanının kimliği (wrkspc_…).</summary>
        public string WorkspaceId { get; set; } = string.Empty;

        /// <summary>Alanın Claude'daki adı (açıldığı andaki şirket adı).</summary>
        public string WorkspaceName { get; set; } = string.Empty;

        /// <summary>Kapalıysa alan durur ama istekler ortak anahtarla gider.</summary>
        public bool IsEnabled { get; set; }

        /// <summary>Claude'un alanı kabul etmeyip isteğin ortak anahtarla gönderildiği son an; yeniden açılınca boşalır.</summary>
        public DateTime? LastRejectedDate { get; set; }

        public virtual Company Company { get; set; } = null!;
    }
}
