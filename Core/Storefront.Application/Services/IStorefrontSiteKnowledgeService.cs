using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.SiteKnowledge;

namespace Storefront.Application.Services;

/// <summary>Panel: mağazanın sitesinden AI ile Bilgi Bankası kaydı hazırlama ("AI ile Yap").</summary>
public interface IStorefrontSiteKnowledgeService
{
    /// <summary>
    /// Sitenin bilgi sayfalarını okur ve mevcut kayıtlarda olmayan bilgileri çıkarır. Hiçbir şey kaydetmez: kullanıcının
    /// onayladıkları KnowledgeBase/create ile eklenir.
    /// </summary>
    Task<SuggestStorefrontSiteKnowledgeResponse> SuggestAsync(Guid userId, SuggestStorefrontSiteKnowledgeRequest request, CancellationToken cancellationToken = default);
}
