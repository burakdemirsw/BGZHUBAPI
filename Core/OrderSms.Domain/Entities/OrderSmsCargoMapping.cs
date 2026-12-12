using System;
using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsCargoMappings — e-ticaret sitesindeki kargo firmasının uygulamadaki kargo eklentisi karşılığı.
/// Satır, siparişlerde yeni bir kargo firması görülünce kendiliğinden açılır (<see cref="IsAutoCreated"/>); kullanıcı
/// panelde uygulamadaki kargoyu seçer. SMS'teki kargo adı ve (sitenin linki yoksa) takip linki buradan gelir.
/// Tekillik: (SourceCompanyExtensionId, ExternalCargoCode).
/// </summary>
public class OrderSmsCargoMapping : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>dbo.CompanyExtensions.Id — kargonun ait olduğu e-ticaret sitesi.</summary>
    public Guid SourceCompanyExtensionId { get; set; }

    /// <summary>Sitedeki kargo firmasının kimliği (Ticimax KargoFirmaID).</summary>
    public string ExternalCargoCode { get; set; } = string.Empty;

    /// <summary>Sitedeki kargo firmasının adı (Ticimax KargoFirmaTanim).</summary>
    public string ExternalCargoName { get; set; } = string.Empty;

    /// <summary>dbo.ExtensionDefinitions.Id — uygulamadaki kargo (kargo kategorisi); boşsa eşlenmemiş.</summary>
    public Guid? CargoExtensionId { get; set; }

    /// <summary>
    /// Site takip linki vermezse kullanılacak adres; {TrackingNumber} yer tutucusu takip numarasıyla doldurulur.
    /// </summary>
    public string? TrackingUrlTemplate { get; set; }

    /// <summary>Satır siparişlerden kendiliğinden açıldıysa true; panelden eklendiyse false.</summary>
    public bool IsAutoCreated { get; set; }

    /// <summary>Bu kargo firmasının bir siparişte en son görüldüğü an (UTC).</summary>
    public DateTime? LastSeenDate { get; set; }

    public Guid? LastUpdatedUserId { get; set; }
}
