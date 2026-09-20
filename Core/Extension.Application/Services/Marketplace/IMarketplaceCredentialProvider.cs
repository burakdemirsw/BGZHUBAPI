using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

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
