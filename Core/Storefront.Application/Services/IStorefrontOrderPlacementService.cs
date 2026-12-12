using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sipariş onayı. Fiyat ve stok onay anında yeniden okunur; özet değiştiyse (ya da istekteki anahtar güncel özetle
/// eşleşmiyorsa) sipariş verilmez, güncel özet döner. Sepet başına tek sipariş kaydı vardır (çift tıklama ikinci
/// sipariş açmaz). Gönderimin sonucu belirsizse sipariş tekrar gönderilmez, "işleniyor" döner.
/// </summary>
public interface IStorefrontOrderPlacementService
{
    /// <summary>Sepetin güncel özet kartı (onay anahtarıyla).</summary>
    Task<StorefrontOrderSummaryCard> BuildSummaryAsync(StorefrontWidget widget, StorefrontCart cart, StorefrontCustomer customer, CancellationToken cancellationToken = default);

    Task<StorefrontActionResult> ConfirmAsync(
        StorefrontWidget widget,
        StorefrontChatSession session,
        string? confirmationKey,
        string? note,
        string? clientIp,
        CancellationToken cancellationToken = default);
}
