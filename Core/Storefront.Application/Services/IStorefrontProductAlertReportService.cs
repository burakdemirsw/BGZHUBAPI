using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.ProductAlert;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: Haber Bekleyenler → Rapor. "Gelince haber ver" ve "fiyatı düşünce haber ver" isteklerinin dönem özeti: istek, giden SMS,
/// bekleme süresi, SMS'ten sonra gelen sipariş, en çok istenen ürünler. Yalnız kullanıcının şirketinin kayıtları sayılır.
/// </summary>
public interface IStorefrontProductAlertReportService
{
    Task<StorefrontProductAlertReportResponse> GetReportAsync(Guid userId, StorefrontProductAlertReportRequest request, CancellationToken cancellationToken = default);
}
