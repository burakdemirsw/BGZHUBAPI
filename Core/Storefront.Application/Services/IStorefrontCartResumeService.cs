using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Sepet hatırlatma SMS'indeki bağlantıyla dönen ziyaretçi.</summary>
public interface IStorefrontCartResumeService
{
    /// <summary>Koda ait hatırlatma; kod bu mağazanın değilse ya da süresi dolduysa STOREFRONT_171.</summary>
    Task<StorefrontCartReminder> FindAsync(StorefrontWidget widget, string? code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sepeti bu sohbette gösterir. Bağlantı sepetin sohbetinden başka bir sohbette açıldıysa (başka cihaz, iletilmiş mesaj)
    /// yalnız ürünler bu sohbetin sepetine eklenir; kişisel bilgi ve adres taşınmaz.
    /// </summary>
    Task<StorefrontActionResult> ResumeAsync(StorefrontWidget widget, StorefrontChatSession session, StorefrontCartReminder reminder, CancellationToken cancellationToken = default);

    /// <summary>"Hatırlatma SMS'i istemiyorum": numaranın kampanya SMS'i izni bütün sohbetlerinde ve müşteri kaydında kalkar.</summary>
    Task<StorefrontActionResult> StopAsync(StorefrontChatSession session, CancellationToken cancellationToken = default);
}
