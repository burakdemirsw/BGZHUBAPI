#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Yayınlanan bildirim. Bir bildirim birden çok kaydı kapsıyorsa (ör. süresi dolan üç soru) her kayıt için ayrı satır
    /// yazılır; böylece aynı kayıt için bildirim ikinci kez gönderilmez.
    /// </summary>
    public class PushNotificationLog : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public string TypeCode { get; set; } = string.Empty;

        /// <summary>Bildirimin konusu olan kayıt (ör. sorunun kimliği); yoksa boş.</summary>
        public string? ReferenceKey { get; set; }

        public string Title { get; set; } = string.Empty;

        /// <summary>Bildirimin alıcı sayısı (yetkili kullanıcılar; cihazında bildirim açık olmayanlar dahil).</summary>
        public int RecipientCount { get; set; }
    }
}
