using System;
using Domain.Entities.Common;
using Storefront.Domain.Constants;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontLeads — ziyaretçinin sohbetteki formla bıraktığı talep: teklif, demo, görüşme (Talepler ekranı). Açık telefon ve e-posta
/// yalnız buradadır, sohbet mesajına yazılmaz. Talebin bilgileri değişmez; panelden yalnız durumu ve notu güncellenir.
/// </summary>
public class StorefrontLead : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Talebin bırakıldığı sohbet.</summary>
    public Guid SessionId { get; set; }
    public string FullName { get; set; } = string.Empty;
    /// <summary>5XXXXXXXXX.</summary>
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    /// <summary>Asistanın yazdığı kısa konu (örn. "Web sitesi yenileme teklifi").</summary>
    public string? Topic { get; set; }
    /// <summary>Ziyaretçinin forma yazdığı açıklama.</summary>
    public string? Message { get; set; }
    /// <summary>Ziyaretçinin aranmak istediği zaman, yazdığı hâliyle (örn. "hafta içi 14:00'ten sonra").</summary>
    public string? PreferredTime { get; set; }
    /// <summary><see cref="StorefrontCodes.LeadStatuses"/></summary>
    public byte StatusCode { get; set; } = StorefrontCodes.LeadStatuses.New;
    /// <summary>Ekibin notu; yalnız panelde görünür.</summary>
    public string? Note { get; set; }
    /// <summary>Durumu ya da notu son değiştiren kullanıcı.</summary>
    public Guid? UpdatedByUserId { get; set; }
    /// <summary>Formu gönderen ziyaretçinin IP adresi.</summary>
    public string? CreatedIp { get; set; }
}
