using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;

namespace Extension.Application.Services.Cargo;

/// <summary>
/// E-ticaret sitesindeki kargo firmasının uygulamadaki kargo karşılığı (Kargo Eşleme). Eşleme site düzeyindedir: (site,
/// sitedeki kargo kodu) başına tek kayıt. Kayıt E-Ticaret SMS → Ayarlar → Kargo Eşleme'de tutulur
/// (<c>dbo.OrderSmsCargoMappings</c>, uygulaması OrderSms.Persistance); sitenin siparişini okuyan her uygulama (SMS'teki kargo
/// adı, sohbetteki kargo hareketleri) aynı kaydı kullanır, ikinci bir eşleme tablosu açılmaz.
/// </summary>
public interface ISiteCargoMappingReader
{
    /// <summary>
    /// Sitedeki kargo kodunun eşlendiği ve şirkette açık olan kargo; kod boşsa, eşlenmemişse ya da kargo eklentisi şirkette
    /// kapalı / pasifse null.
    /// </summary>
    Task<SiteCargoMatch?> FindAsync(
        Guid companyId,
        Guid siteCompanyExtensionId,
        string? cargoCode,
        CancellationToken cancellationToken = default);
}
