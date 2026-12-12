using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Widget ayarı açıksa siparişten önce cep telefonunun SMS koduyla doğrulanması. Kod 6 hanelidir, 5 dakika geçerlidir;
/// oturumda en fazla 3 kod gönderilir ve kod başına 5 deneme hakkı vardır. Kodun yalnız özeti saklanır.
/// </summary>
public interface IStorefrontPhoneVerificationService
{
    /// <summary>Numara bu oturumda doğrulandı mı.</summary>
    bool IsVerified(StorefrontChatSession session, string phone);

    /// <summary>Bu numaraya gönderilmiş ve süresi dolmamış kod var mı.</summary>
    bool HasPendingCode(StorefrontChatSession session, string phone);

    /// <summary>Yeni kod üretir, SMS ile gönderir ve oturuma yazar (kaydeder).</summary>
    Task<StorefrontPhoneVerificationCard> SendCodeAsync(StorefrontWidget widget, StorefrontChatSession session, string phone, CancellationToken cancellationToken = default);

    /// <summary>Bekleyen kodun kartı (yeniden göndermeden).</summary>
    StorefrontPhoneVerificationCard GetPendingCard(StorefrontChatSession session);

    /// <summary>Kodu doğrular; doğruysa numara oturumda doğrulanmış olur (kaydetmez). Yanlışsa hata fırlatır (deneme sayısı kaydedilir).</summary>
    Task VerifyAsync(StorefrontChatSession session, string? code, CancellationToken cancellationToken = default);
}
