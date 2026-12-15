using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Şirketin izlenmesini istediği site (bildirim gönderen e-ticaret sitesi bağlantısı) ve ürün listesinin okunma durumu.
/// </summary>
public class SmartAlertSource : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }

    /// <summary>Site izleniyor mu; seçimi kaldırılan sitenin satırı silinmez.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Ürün listesinin okunması istendi (UTC): site seçilince ya da Ürün listesini yenile'ye basılınca. Okuma bitince
    /// <see cref="LastProductSuccessDate"/> ya da <see cref="LastProductError"/> yazılır.
    /// </summary>
    public DateTime? LastProductRunDate { get; set; }

    /// <summary>Ürün listesinin en son eksiksiz okunduğu an (UTC).</summary>
    public DateTime? LastProductSuccessDate { get; set; }

    /// <summary>Art arda başarısız ürün listesi okuması; başarılı okumada sıfırlanır.</summary>
    public int ProductFailureCount { get; set; }

    public string? LastProductError { get; set; }
}
