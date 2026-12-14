using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Widget;

namespace Storefront.Application.Services;

/// <summary>Panel: şirketin site chatbotu ayarı. Şirket her zaman kullanıcıdan çözülür.</summary>
public interface IStorefrontWidgetService
{
    /// <summary>Kayıtlı widget (yoksa null) ve bağlanabilecek e-ticaret eklentileri.</summary>
    Task<StorefrontWidgetPageResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Widget'ı açar ya da günceller; ilk kayıtta genel anahtar üretilir.</summary>
    Task<StorefrontWidgetResponse> SaveAsync(Guid userId, SaveStorefrontWidgetRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sitenin son siparişlerinde görülen sipariş kaynaklarının adları (siteden canlı okunur); sohbetten verilen siparişin
    /// kaynağı bunlardan seçilebilir.
    /// </summary>
    Task<IReadOnlyList<string>> GetOrderSourcesAsync(Guid userId, Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Yeni genel anahtar üretir; sitedeki eski script çalışmaz hâle gelir.</summary>
    Task<StorefrontWidgetResponse> RegenerateKeyAsync(Guid userId, CancellationToken cancellationToken = default);
}
