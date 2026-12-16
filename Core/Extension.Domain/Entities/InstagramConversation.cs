using System;
using System.Collections.Generic;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// dbo.InstagramConversations — şirketin Instagram hesabına bir kişinin yazdığı doğrudan mesajlar (DM). Şirketin Instagram
/// bağlantısına (<see cref="CompanyExtension"/>) bağlıdır; kişi Instagram'ın bu hesaba özel verdiği kimlikle tanınır.
/// Tekillik: (CompanyExtensionId, CustomerExternalId). Sohbetler ekranı bunu Mesaj Merkezi adaptörüyle okur.
/// </summary>
public class InstagramConversation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }

    /// <summary>Şirketin Instagram profesyonel hesabının kimliği (bildirimdeki entry.id).</summary>
    public string AccountExternalId { get; set; } = string.Empty;

    /// <summary>Kişinin bu hesaba özel Instagram kimliği (IGSID); cevap bu kimliğe gider.</summary>
    public string CustomerExternalId { get; set; } = string.Empty;

    /// <summary>Kişinin kullanıcı adı ve adı; Instagram'dan okunabildiyse dolu.</summary>
    public string? CustomerUsername { get; set; }
    public string? CustomerName { get; set; }

    /// <summary>Kişinin son mesajı; Instagram cevaba bu tarihten sonra 24 saat izin verir.</summary>
    public DateTime? LastCustomerMessageDate { get; set; }

    public DateTime? LastMessageDate { get; set; }

    public virtual Company Company { get; set; } = null!;
    public virtual CompanyExtension CompanyExtension { get; set; } = null!;
    public virtual ICollection<InstagramMessage> Messages { get; set; } = [];
}
