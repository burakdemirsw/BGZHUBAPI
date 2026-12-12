using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbette sipariş tamamlama adımları: müşteri bilgisi → (ayar açıksa) telefon doğrulama → teslimat adresi →
/// ödeme yöntemi → özet → onay. Her adımın sonucu bir sonraki adımın kartıdır; eksik adım varsa o adımın kartı döner.
/// </summary>
public interface IStorefrontCheckoutService
{
    /// <summary>İşlem sipariş tamamlama adımlarından biri mi.</summary>
    bool CanHandle(string action);

    Task<StorefrontActionResult> HandleAsync(
        string action,
        StorefrontWidget widget,
        StorefrontChatSession session,
        StorefrontChatActionRequest request,
        StorefrontClientContext client,
        CancellationToken cancellationToken = default);
}
