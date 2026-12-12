using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiAppModel;

namespace Ai.Application.Services
{
    /// <summary>
    /// AI uygulamalarının modeli (dbo.AiAppModelSettings): uygulama + şirket başına seçim, boş şirket genel varsayılan.
    /// Çözüm sırası: şirketin seçimi → uygulamanın genel varsayılanı → ilk aktif sağlayıcının modelleri (öncelik
    /// sırasıyla). Pasife alınan sağlayıcı / model atlanır. Modeli yalnız Sistem Yöneticisi değiştirir.
    /// </summary>
    public interface IAiAppModelService
    {
        /// <summary>Uygulamanın genel ve kullanıcının şirketine özel seçimi, kullanılan model; Sistem Yöneticisi'ne seçenekler.</summary>
        Task<AiAppModelSettingsResponse> GetAsync(Guid userId, AiAppModelRequest request, CancellationToken cancellationToken = default);

        /// <summary>Seçimi kaydeder ya da siler (yalnız Sistem Yöneticisi).</summary>
        Task<AiAppModelSettingsResponse> SaveAsync(Guid userId, SaveAiAppModelRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Uygulamanın şirkette kullanacağı model; aktif sağlayıcı / model hiç yoksa null. Sonuç kısa süre önbelleklenir,
        /// kaydetme bu sunucudaki önbelleği temizler.
        /// </summary>
        Task<AiAppModelSelection?> ResolveAsync(string appCode, Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>Aktif sağlayıcılar (oluşturulma sırasıyla) ve kodu dolu aktif modelleri (öncelik sırasıyla).</summary>
        Task<List<AiModelProviderOption>> GetProviderOptionsAsync(CancellationToken cancellationToken = default);

        /// <summary>Sağlayıcı aktif ve modelleri var mı, model verildiyse o sağlayıcının aktif modeli mi; değilse <c>AI_026</c>.</summary>
        Task EnsureSelectableAsync(Guid aiProviderId, Guid? aiModelId, CancellationToken cancellationToken = default);
    }
}
