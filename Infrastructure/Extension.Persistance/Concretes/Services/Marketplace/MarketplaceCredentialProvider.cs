using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Repositories;
using Extension.Application.Services.Cargo;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Marketplace;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.Marketplace;
/// <summary>
/// CompanyExtensionSettings üzerinden pazaryeri kimlik bilgilerini çözümler.
/// </summary>
public class MarketplaceCredentialProvider : IMarketplaceCredentialProvider
{
    private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
    private readonly ICompanyExtensionRepository _companyExtensionRepository;
    private readonly ICompanyExtensionSettingRepository _companyExtensionSettingRepository;
    private readonly IExtensionConnectionTestScope _connectionTestScope;

    public MarketplaceCredentialProvider(
        IExtensionDefinitionRepository extensionDefinitionRepository,
        ICompanyExtensionRepository companyExtensionRepository,
        ICompanyExtensionSettingRepository companyExtensionSettingRepository,
        IExtensionConnectionTestScope connectionTestScope)
    {
        _extensionDefinitionRepository = extensionDefinitionRepository;
        _companyExtensionRepository = companyExtensionRepository;
        _companyExtensionSettingRepository = companyExtensionSettingRepository;
        _connectionTestScope = connectionTestScope;
    }

    public async Task<MarketplaceCredentials> GetCredentialsAsync(Guid companyId, string providerCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerCode))
            throw new ArgumentException("Provider code zorunludur.", nameof(providerCode));

        var normalizedCode = providerCode.Trim();

        var extension = await _extensionDefinitionRepository
            .GetWhere(x => x.IsActive && x.Code.ToLower() == normalizedCode.ToLower(), tracking: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await FindByCargoProviderCodeAsync(normalizedCode, cancellationToken)
            ?? throw new InvalidOperationException($"'{providerCode}' extension tanımı bulunamadı.");

        var companyExtension = await _companyExtensionRepository
            .GetWhere(x => x.CompanyId == companyId && x.ExtensionId == extension.Id && x.IsEnabled, tracking: false)
            .Select(x => new { x.IsConnectionTestPassed, x.IsLegacyConnection })
            .FirstOrDefaultAsync(cancellationToken);

        if (companyExtension is null)
            throw new InvalidOperationException($"'{providerCode}' extension'ı şirket için aktif değil.");

        // Bağlantı testini geçmemiş ERP / web sitesi / pazaryeri eklentisinden veri çekilmez; test kendisi bu kontrolü atlar.
        if (!_connectionTestScope.IsActive &&
            !ExtensionConnectionReadiness.IsReady(extension.Code, companyExtension.IsConnectionTestPassed, companyExtension.IsLegacyConnection))
        {
            throw new InvalidOperationException(companyExtension.IsConnectionTestPassed == false
                ? $"{extension.Name} bağlantısının son testi başarısız. Eklenti Ayarları'nda bilgileri kontrol edip yeniden test edin."
                : $"{extension.Name} bağlantısı test edilmedi. Eklenti Ayarları'nda bağlantıyı test edin.");
        }

        var settings = await _companyExtensionSettingRepository
            .GetWhere(x => x.CompanyId == companyId && x.ExtensionId == extension.Id, tracking: false)
            .ToListAsync(cancellationToken);

        var values = settings
            .Where(x => !string.IsNullOrWhiteSpace(x.Key))
            .GroupBy(x => x.Key.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last().Value?.Trim() ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        return new MarketplaceCredentials(extension.Code, values);
    }

    /// <summary>
    /// Kargo firmalarının <c>ExtensionDefinitions.Code</c> değeri serbest yazılır ("dhl kargo",
    /// "Sürat Kargo"); kod tarafı kanonik kodu (dhlcargo, suratcargo ...) kullanır. Tam eşleşme
    /// bulunamadığında aktif tanımlar aynı çözümlemeden geçirilip eşleştirilir.
    /// </summary>
    private async Task<Extension.Domain.Entities.ExtensionDefinition?> FindByCargoProviderCodeAsync(
        string providerCode,
        CancellationToken cancellationToken)
    {
        var canonicalCode = CargoProviderCodes.Resolve(providerCode);
        if (canonicalCode is null)
            return null;

        var definitions = await _extensionDefinitionRepository
            .GetWhere(x => x.IsActive, tracking: false)
            .ToListAsync(cancellationToken);

        return definitions.FirstOrDefault(x => CargoProviderCodes.Resolve(x.Code) == canonicalCode);
    }
}
