#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Şirketin bir uygulamada bildirim SMS'lerini gönderen SMS terminali (NetGSM, Telsam eklentisi). Uygulamanın Ayarlar ekranındaki
    /// Bildirimler bölümünden seçilir; seçilmemişse ya da eklenti şirkette kapalıysa SMS gitmez (bildirim ve mail yine gider).
    /// </summary>
    public class NotificationSmsSetting : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>Uygulama Tanımları'ndaki uygulama kodu (ör. SMART_ALERTS).</summary>
        public string AppCode { get; set; } = string.Empty;

        /// <summary>Şirketin SMS terminali eklentisi (dbo.CompanyExtensions); boşsa seçilmemiş.</summary>
        public Guid? CompanyExtensionId { get; set; }

        public Guid? UpdatedByUserId { get; set; }
    }
}
