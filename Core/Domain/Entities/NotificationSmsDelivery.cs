#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Bildirimin SMS olarak bir kullanıcıya gönderilme denemesi. Şirketin günlük bildirim SMS'i sınırı gönderilenlerden sayılır;
    /// gönderilemeyenin nedeni de yazılır. Telefon numarası saklanmaz (kullanıcının kaydındadır).
    /// </summary>
    public class NotificationSmsDelivery : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public string AppCode { get; set; } = string.Empty;
        public string TypeCode { get; set; } = string.Empty;
        public Guid UserId { get; set; }

        /// <summary>Kullanılan SMS sağlayıcısı (netgsm, telsam).</summary>
        public string? ProviderCode { get; set; }

        public bool IsSent { get; set; }

        /// <summary>Gönderilemediyse nedeni.</summary>
        public string? ErrorMessage { get; set; }
    }
}
