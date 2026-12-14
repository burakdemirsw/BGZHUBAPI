using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Şirketin izlenmesini istediği satış kanalı (e-ticaret sitesi ya da pazaryeri bağlantısı) ve okuma durumu.
/// </summary>
public class SmartAlertSource : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }

    /// <summary>Kanal izleniyor mu; seçimi kaldırılan kanalın satırı silinmez, okuma durumu korunur.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Siparişleri bu andan beri eksiksiz bilinir (UTC); satış hızı ve olağan sipariş sayısı buna göre hesaplanır.</summary>
    public DateTime? OrdersCoveredFrom { get; set; }

    public DateTime? LastOrderRunDate { get; set; }
    public DateTime? LastOrderSuccessDate { get; set; }

    /// <summary>Art arda başarısız sipariş okuması; başarılı okumada sıfırlanır.</summary>
    public int OrderFailureCount { get; set; }
    public string? LastOrderError { get; set; }

    public DateTime? LastProductRunDate { get; set; }
    public DateTime? LastProductSuccessDate { get; set; }
    public int ProductFailureCount { get; set; }
    public string? LastProductError { get; set; }
}
