using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;

namespace Storefront.Application.Services;

/// <summary>Mesajdaki bağlantının önizlemesi (başlık, açıklama, görsel). Sonuç kısa süre önbellekte tutulur.</summary>
public interface IStorefrontLinkPreviewService
{
    /// <summary>
    /// Metindeki ilk http(s) bağlantısının önizlemesi; bağlantı yoksa, sayfa okunamazsa ya da başlığı yoksa null. Sunucunun
    /// iç ağındaki adreslere istek gitmez.
    /// </summary>
    Task<StorefrontLinkPreviewResponse?> GetAsync(string? text, CancellationToken cancellationToken = default);
}
