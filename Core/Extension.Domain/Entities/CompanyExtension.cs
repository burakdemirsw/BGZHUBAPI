using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    public class CompanyExtension : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid ExtensionId { get; set; }
        public bool IsEnabled { get; set; } = true;
        /// <summary>AI Sohbet'te kullanılsın mı; kapalıysa eklenti açık kalır ama sohbette görünmez, AI ondan bilgi almaz.</summary>
        public bool IsChatEnabled { get; set; } = true;
        public int Priority { get; set; }

        /// <summary>
        /// Son bağlantı testinin sonucu; null: test edilmedi ya da bağlantı bilgisi testten sonra değişti.
        /// Testi olan sağlayıcıda (ERP, web sitesi, pazaryeri) testi geçmeyen eklentiden veri çekilmez.
        /// </summary>
        public bool? IsConnectionTestPassed { get; set; }

        /// <summary>Son bağlantı testinin zamanı.</summary>
        public DateTime? ConnectionTestDate { get; set; }

        /// <summary>Son testin müşteriye gösterilen sonucu (hata nedeni ya da başarı özeti).</summary>
        public string? ConnectionTestMessage { get; set; }

        /// <summary>
        /// Bağlantı testi gelmeden önce kullanımda olan kayıt: test edilene ya da bağlantı bilgisi değişene kadar hazır sayılır.
        /// </summary>
        public bool IsLegacyConnection { get; set; }

        public virtual Company Company { get; set; }
        public virtual ExtensionDefinition Extension { get; set; }
    }
}
