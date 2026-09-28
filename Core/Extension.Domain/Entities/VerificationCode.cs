using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Müşteriye SMS ile gönderilen doğrulama kodu. Kaydın hangi belgeye ait olduğu
    /// <see cref="ReferenceNumber"/> ile taşınır (sipariş numarası, fatura numarası ...);
    /// kaynak sağlayıcı <see cref="ExtensionId"/> ile şirket bazında ayrışır.
    /// </summary>
    /// <remarks>
    /// Yaşam döngüsü: kayıt oluşturulduğunda <see cref="IsActive"/> false'tur (kod henüz gönderilmedi),
    /// SMS sağlayıcısına (NetGsm) başarıyla iletilince true'ya çekilir, müşteri kodu doğrulayınca
    /// tekrar false'a döner — böylece aynı kod ikinci kez kullanılamaz.
    /// Aynı belge için birden çok kod istenebilir (kullanıcı sayfayı yenileyip tekrar gönderebilir);
    /// eski kodlar iptal edilmez, <see cref="ExpireDate"/> gelene kadar geçerli kalır.
    /// </remarks>
    public class VerificationCode : BaseEntity
    {
        /// <summary>Kodun bağlı olduğu belge numarası (sipariş / fatura / iade ...).</summary>
        public string ReferenceNumber { get; set; } = string.Empty;

        public Guid CompanyId { get; set; }

        /// <summary>dbo.ExtensionDefinitions (Id) — kaydı doğuran sağlayıcı (trendyol, nebim ...).</summary>
        public Guid ExtensionId { get; set; }

        /// <summary>
        /// dbo.ExtensionDefinitions (Code) — aynı sağlayıcının okunabilir kodu ('ticimax', 'ikas' ...).
        /// Kayıt açılırken <see cref="ExtensionId"/>'den çözülür; elle yazılmaz.
        /// </summary>
        public string ExtensionCode { get; set; } = string.Empty;

        /// <summary>Müşteriye gönderilen 6 haneli doğrulama kodu (baştaki sıfırlar korunur).</summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>Kod gönderildi ve doğrulanmayı bekliyor mu? Oluşturmada false, doğrulamadan sonra tekrar false.</summary>
        public bool IsActive { get; set; }

        /// <summary>Kodun geçerlilik bitişi (UTC). Bu andan sonra kod aktif olsa bile doğrulanamaz.</summary>
        public DateTime ExpireDate { get; set; }

        // Navigation properties
        public virtual Company Company { get; set; } = null!;
        public virtual ExtensionDefinition Extension { get; set; } = null!;
    }
}
