using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Report;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: asistanın Raporlar ekranı (AI / temsilci payı, yanıt süreleri, mesai dışı mesajlar, trafik, kazanç). Şirket
/// kullanıcıdan çözülür; kazanç varsayımları şirket başına saklanır.
/// </summary>
public interface IStorefrontReportService
{
    Task<StorefrontReportResponse> GetReportAsync(Guid userId, StorefrontReportRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbetten gelen satışın rakamlarını oluşturan siparişler; dönem özetinkiyle aynı kuralla çözülür.</summary>
    Task<StorefrontReportSalesOrdersResponse> GetSalesOrdersAsync(Guid userId, StorefrontReportRequest request, CancellationToken cancellationToken = default);

    Task<StorefrontReportSettingsResponse> GetSettingsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<StorefrontReportSettingsResponse> SaveSettingsAsync(Guid userId, StorefrontReportSettingsRequest request, CancellationToken cancellationToken = default);
}
