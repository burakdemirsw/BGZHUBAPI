using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Knowledge;

namespace Storefront.Application.Services;

/// <summary>Panel: sohbetin kullandığı mağaza bilgileri. Şirket her zaman kullanıcıdan çözülür.</summary>
public interface IStorefrontKnowledgeService
{
    /// <summary>Şirketin mağaza bilgileri (sıra numarasına göre).</summary>
    Task<IReadOnlyList<StorefrontKnowledgeResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Mağaza bilgisini ekler ya da günceller.</summary>
    Task<StorefrontKnowledgeResponse> SaveAsync(Guid userId, SaveStorefrontKnowledgeRequest request, CancellationToken cancellationToken = default);

    /// <summary>Mağaza bilgisini siler.</summary>
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}
