using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// Şirkete ait pazaryeri ayarlarını (CompanyExtensionSettings) çözümler.
/// </summary>
public interface IMarketplaceCredentialProvider
{
    /// <summary>
    /// Verilen extension kodu için şirketin aktif ayarlarını döner.
    /// </summary>
    Task<MarketplaceCredentials> GetCredentialsAsync(Guid companyId, string providerCode, CancellationToken cancellationToken = default);
}

/// <summary>
/// Trendyol okuma (select) operasyonları.
/// </summary>
public interface ITrendyolService
{
    /// <summary>
    /// Trendyol siparişlerini filtre parametreleriyle çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol siparişlerini tarih aralığına göre çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int page = 0, int size = 50, string? status = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da sipariş numarasına göre sipariş çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da paket numarasına göre sipariş/paket çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrderByPackageNumberAsync(Guid companyId, string packageNumber, CancellationToken cancellationToken = default);
}

/// <summary>
/// Ticimax okuma (select) operasyonları.
/// </summary>
public interface ITicimaxService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// İkas okuma (select) operasyonları.
/// </summary>
public interface IIkasService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IkasOrderQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// Hepsiburada okuma (select) operasyonları.
/// </summary>
public interface IHepsiburadaService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, HepsiburadaOrderQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// MNG Kargo okuma (select) operasyonları.
/// </summary>
public interface IMngCargoService
{
    /// <summary>
    /// MNG Kargo gönderi durumunu shipmentId ile çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetPackageStatusAsync(Guid companyId, MngPackageStatusQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// Hepsijet Kargo okuma (select) operasyonları.
/// </summary>
public interface IHepsijetCargoService
{
    /// <summary>
    /// Hepsijet gönderi takip bilgisini barkod ile çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetTrackingAsync(Guid companyId, HepsijetTrackingQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// Yurtiçi Kargo okuma (select) operasyonları.
/// </summary>
public interface IYurticiCargoService
{
    /// <summary>
    /// Yurtiçi Kargo gönderi takip bilgisini kargo barkodu ile çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetTrackingAsync(Guid companyId, YurticiTrackingQuery query, CancellationToken cancellationToken = default);
}
