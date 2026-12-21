using System;
using System.Collections.Generic;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// dbo.WhatsAppConversations — şirketin WhatsApp Business numarasına bir kişinin yazdığı mesajlar. Şirketin WhatsApp
/// bağlantısına (<see cref="CompanyExtension"/>) bağlıdır; kişi WhatsApp kimliğiyle (wa_id, ülke koduyla telefon numarası)
/// tanınır. Tekillik: (CompanyExtensionId, CustomerWaId). Sohbetler ekranı bunu Mesaj Merkezi adaptörüyle okur.
/// </summary>
public class WhatsAppConversation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }

    /// <summary>Şirketin numarasının WhatsApp'taki kimliği (Phone Number ID; bildirimdeki metadata.phone_number_id).</summary>
    public string PhoneNumberId { get; set; } = string.Empty;

    /// <summary>Kişinin WhatsApp kimliği (wa_id): ülke koduyla telefon numarası, yalnız rakam. Cevap bu numaraya gider.</summary>
    public string CustomerWaId { get; set; } = string.Empty;

    /// <summary>Kişinin WhatsApp'taki profil adı; bildirimde geldiyse dolu.</summary>
    public string? CustomerName { get; set; }

    /// <summary>Kişinin son mesajı; WhatsApp serbest cevaba bu tarihten sonra 24 saat izin verir.</summary>
    public DateTime? LastCustomerMessageDate { get; set; }

    public DateTime? LastMessageDate { get; set; }

    /// <summary>Kişinin giden mesajları en son okuduğu an (WhatsApp'ın "read" bildirimi); okuma bilgisini kapattıysa boş kalır.</summary>
    public DateTime? CustomerReadDate { get; set; }

    public virtual Company Company { get; set; } = null!;
    public virtual CompanyExtension CompanyExtension { get; set; } = null!;
    public virtual ICollection<WhatsAppMessage> Messages { get; set; } = [];
}
