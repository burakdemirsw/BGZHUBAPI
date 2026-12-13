#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Kullanıcıya giden bildirimin uygulama içindeki kaydı (zil simgesi). Cihaza giden bildirimle aynı metni taşır;
    /// her alıcı için ayrı satırdır.
    /// </summary>
    public class NotificationInboxItem : BaseEntity
    {
        public Guid UserId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Body { get; set; }

        /// <summary>Dokununca açılan sayfa (uygulama içi adres, / ile başlar).</summary>
        public string Url { get; set; } = string.Empty;

        /// <summary>Aynı etiketli yeni bildirim, okunmamış öncekinin yerine geçer; boşsa her bildirim ayrı durur.</summary>
        public string? Tag { get; set; }

        public bool IsRead { get; set; }
        public DateTime? ReadDate { get; set; }

        public virtual User? User { get; set; }
    }
}
