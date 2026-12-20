using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Extension.Application.Services.ConnectionTest;
using Microsoft.EntityFrameworkCore;
using Wms.Persistance.Concretes.Services.OrderImport;

namespace Wms.Persistance.Concretes.Services.Transfers
{
    /// <summary>
    /// Veri çekilebilecek mağazalar: şirketlerin açık pazaryeri / site eklentileri. Ana veritabanından yalnız okunur; ürün ve
    /// sipariş aktarımı ile Ayarlar ekranı aynı listeyi kullanır.
    /// </summary>
    public sealed class WmsSourceStoreReader(
        ICompanyExtensionRepository companyExtensionRepository,
        IExtensionDefinitionRepository extensionDefinitionRepository)
    {
        /// <summary>
        /// <paramref name="providerCodes"/> sağlayıcılarının (<see cref="WmsImportText.NormalizeProvider"/> biçiminde) açık mağazaları;
        /// <paramref name="companyId"/> verilmezse bütün şirketlerinki.
        /// </summary>
        public async Task<List<WmsSourceStore>> GetAsync(IReadOnlyCollection<string> providerCodes, Guid? companyId, CancellationToken cancellationToken = default)
        {
            // Eklenti kodu sağlayıcı koduyla Türkçe harf farkına takılmadan eşleşir ("İkas" → "ikas").
            var definitions = (await extensionDefinitionRepository
                    .GetWhere(d => d.IsActive, tracking: false)
                    .Select(d => new { d.Id, d.Code, d.Name, d.PhotoUrl })
                    .ToListAsync(cancellationToken))
                .Where(d => providerCodes.Contains(WmsImportText.NormalizeProvider(d.Code)))
                .ToDictionary(d => d.Id);
            if (definitions.Count == 0)
                return [];

            var definitionIds = definitions.Keys.ToList();
            var query = companyExtensionRepository.GetWhere(x => x.IsEnabled && definitionIds.Contains(x.ExtensionId), tracking: false);
            if (companyId.HasValue)
                query = query.Where(x => x.CompanyId == companyId.Value);

            var companyExtensions = await query
                .OrderBy(x => x.CompanyId).ThenBy(x => x.Priority)
                .Select(x => new { x.Id, x.CompanyId, x.ExtensionId, x.IsConnectionTestPassed, x.IsLegacyConnection })
                .ToListAsync(cancellationToken);

            return companyExtensions
                .Select(x =>
                {
                    var definition = definitions[x.ExtensionId];
                    return new WmsSourceStore(
                        x.CompanyId,
                        x.Id,
                        WmsImportText.NormalizeProvider(definition.Code),
                        definition.Name,
                        definition.PhotoUrl,
                        ExtensionConnectionReadiness.IsReady(definition.Code, x.IsConnectionTestPassed, x.IsLegacyConnection));
                })
                .ToList();
        }
    }

    /// <summary>Şirketin bağlı mağazası. <c>IsReady</c>: bağlantı testi geçti mi; geçmeyen bağlantıdan veri çekilmez.</summary>
    public sealed record WmsSourceStore(
        Guid CompanyId,
        Guid CompanyExtensionId,
        string ProviderCode,
        string Name,
        string? PhotoUrl,
        bool IsReady);
}
