using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbetler ekranında tek mesajla yapılan işlemler: tepki, düzenleme, yıldız, iletme, bağlantı önizleme; temsilcinin ürün
/// kartı ve sesli mesajı. Sohbet oturumdaki kullanıcının şirketinde değilse bulunamadı (STOREFRONT_019) sayılır.
/// </summary>
public interface IStorefrontMessageService
{
    /// <summary>Ziyaretçinin mesajına emoji bırakır ya da (boşsa) kaldırır; ziyaretçi sohbet penceresinde görür. AI'yı durdurmaz.</summary>
    Task<StorefrontConversationMessageResponse> SetReactionAsync(Guid userId, SetStorefrontMessageReactionRequest request, CancellationToken cancellationToken = default);

    /// <summary>Temsilcinin kendi yazdığı metni değiştirir; ziyaretçi yeni hâlini "düzenlendi" notuyla görür.</summary>
    Task<StorefrontConversationMessageResponse> EditAsync(Guid userId, EditStorefrontMessageRequest request, CancellationToken cancellationToken = default);

    /// <summary>Mesajı yıldızlar ya da yıldızını kaldırır (yalnız panelde, şirketteki herkes için).</summary>
    Task<StorefrontConversationMessageResponse> SetStarredAsync(Guid userId, SetStorefrontMessageStarredRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mesajı seçilen sohbetlere temsilci mesajı olarak iletir. Sepet, sipariş ve form kartları iletilmez (başka müşterinin
    /// bilgisini taşır). Süresi dolan ya da engellenen sohbet atlanır, nedeni cevapta döner.
    /// </summary>
    Task<ForwardStorefrontMessageResponse> ForwardAsync(Guid userId, ForwardStorefrontMessageRequest request, CancellationToken cancellationToken = default);

    /// <summary>Mesajdaki ilk bağlantının önizlemesi; yoksa null.</summary>
    Task<StorefrontLinkPreviewResponse?> GetLinkPreviewAsync(Guid userId, StorefrontMessageIdRequest request, CancellationToken cancellationToken = default);

    /// <summary>Ürünü siteden canlı fiyat ve stokla okuyup kartını gönderir; satışta olmayan ürün gönderilmez (STOREFRONT_065).</summary>
    Task<SendStorefrontConversationMessageResponse> SendProductAsync(Guid userId, SendStorefrontProductRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sesli mesaj gönderir; kayıt yazıya dökülebiliyorsa metni de mesaja yazılır.</summary>
    Task<SendStorefrontConversationMessageResponse> SendVoiceAsync(Guid userId, SendStorefrontVoiceRequest request, CancellationToken cancellationToken = default);

    /// <summary>Ses kaydının en uzun süresi ve yazıya dökmenin açık olup olmadığı.</summary>
    Task<StorefrontVoiceSettingsResponse> GetVoiceSettingsAsync(CancellationToken cancellationToken = default);
}
