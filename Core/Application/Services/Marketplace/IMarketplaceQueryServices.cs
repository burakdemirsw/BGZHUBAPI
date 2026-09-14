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
public interface ITrendyolSelectService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// Ticimax okuma (select) operasyonları.
/// </summary>
public interface ITicimaxSelectService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// İkas okuma (select) operasyonları.
/// </summary>
public interface IIkasSelectService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IkasOrderQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// Hepsiburada okuma (select) operasyonları.
/// </summary>
public interface IHepsiburadaSelectService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, HepsiburadaOrderQuery query, CancellationToken cancellationToken = default);
}
