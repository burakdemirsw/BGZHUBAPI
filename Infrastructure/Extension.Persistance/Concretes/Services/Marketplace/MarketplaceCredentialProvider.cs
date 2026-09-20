using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Repositories;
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

    public MarketplaceCredentialProvider(
        IExtensionDefinitionRepository extensionDefinitionRepository,
        ICompanyExtensionRepository companyExtensionRepository,
        ICompanyExtensionSettingRepository companyExtensionSettingRepository)
    {
        _extensionDefinitionRepository = extensionDefinitionRepository;
        _companyExtensionRepository = companyExtensionRepository;
        _companyExtensionSettingRepository = companyExtensionSettingRepository;
    }

    public async Task<MarketplaceCredentials> GetCredentialsAsync(Guid companyId, string providerCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerCode))
            throw new ArgumentException("Provider code zorunludur.", nameof(providerCode));

        var normalizedCode = providerCode.Trim();

        var extension = await _extensionDefinitionRepository
            .GetWhere(x => x.IsActive && x.Code.ToLower() == normalizedCode.ToLower(), tracking: false)
            .FirstOrDefaultAsync(cancellationToken);

        if (extension is null)
            throw new InvalidOperationException($"'{providerCode}' extension tanımı bulunamadı.");

        var hasEnabledCompanyExtension = await _companyExtensionRepository
            .GetWhere(x => x.CompanyId == companyId && x.ExtensionId == extension.Id && x.IsEnabled, tracking: false)
            .AnyAsync(cancellationToken);

        if (!hasEnabledCompanyExtension)
            throw new InvalidOperationException($"'{providerCode}' extension'ı şirket için aktif değil.");

        var settings = await _companyExtensionSettingRepository
            .GetWhere(x => x.CompanyId == companyId && x.ExtensionId == extension.Id, tracking: false)
            .ToListAsync(cancellationToken);

        var values = settings
            .Where(x => !string.IsNullOrWhiteSpace(x.Key))
            .GroupBy(x => x.Key.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last().Value?.Trim() ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        return new MarketplaceCredentials(extension.Code, values);
    }
}
