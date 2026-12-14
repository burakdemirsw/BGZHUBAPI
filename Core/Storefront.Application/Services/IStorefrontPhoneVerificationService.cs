using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Cep telefonunun SMS koduyla doğrulanması (widget ayarı açıksa siparişten önce; sipariş durumu sorulunca). Kod 6 hanelidir, 5 dakika geçerlidir;
/// oturumda en fazla 3 kod gönderilir ve kod başına 5 deneme hakkı vardır. Kodun yalnız özeti saklanır.
/// </summary>
public interface IStorefrontPhoneVerificationService
{
    /// <summary>Numara bu oturumda doğrulandı mı.</summary>
    bool IsVerified(StorefrontChatSession session, string phone);

    /// <summary>
    /// Numara son yarım saat içinde mi doğrulandı. Oturum günlerce açık kalabildiği için geri alınamayan işlem (sipariş iptali)
    /// bunu ister.
    /// </summary>
    bool IsRecentlyVerified(StorefrontChatSession session, string phone);

    /// <summary>Bu numaraya gönderilmiş ve süresi dolmamış kod var mı.</summary>
    bool HasPendingCode(StorefrontChatSession session, string phone);

    /// <summary>
    /// Yeni kod üretir, SMS ile gönderir ve oturuma yazar (kaydeder). smsProviderCode: kodu gönderecek terminal; boşsa şirketin
    /// varsayılan SMS eklentisi.
    /// </summary>
    Task<StorefrontPhoneVerificationCard> SendCodeAsync(StorefrontWidget widget, StorefrontChatSession session, string phone, string? smsProviderCode = null, CancellationToken cancellationToken = default);

    /// <summary>Bekleyen kodun kartı (yeniden göndermeden).</summary>
    StorefrontPhoneVerificationCard GetPendingCard(StorefrontChatSession session);

    /// <summary>Kodu doğrular; doğruysa numara oturumda doğrulanmış olur (kaydetmez). Yanlışsa hata fırlatır (deneme sayısı kaydedilir).</summary>
    Task VerifyAsync(StorefrontChatSession session, string? code, CancellationToken cancellationToken = default);
}
