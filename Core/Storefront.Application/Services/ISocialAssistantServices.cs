using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.SocialAssistant;

namespace Storefront.Application.Services;

/// <summary>Sosyal Medya AI Asistanı'nın ayarları (Ayarlar ekranı); kullanıcının şirketi için.</summary>
public interface ISocialAssistantSettingService
{
    Task<SocialAssistantSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<SocialAssistantSettingsResponse> SaveAsync(Guid userId, SaveSocialAssistantSettingsRequest request, CancellationToken cancellationToken = default);
    Task<SocialAssistantChannelResponse> SetChannelAsync(Guid userId, SetSocialAssistantChannelRequest request, CancellationToken cancellationToken = default);

    /// <summary>Asistanın cevap yazmadığı hesaplar (en yeni önce).</summary>
    Task<IReadOnlyList<SocialAssistantBlockedAccountResponse>> GetBlockedAccountsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Hesabı engeller; zaten engelliyse var olan kayıt döner.</summary>
    Task<SocialAssistantBlockedAccountResponse> AddBlockedAccountAsync(Guid userId, AddSocialAssistantBlockedAccountRequest request, CancellationToken cancellationToken = default);

    /// <summary>Engeli kaldırır; kayıt yoksa bir şey yapmaz.</summary>
    Task RemoveBlockedAccountAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}

/// <summary>Bir sosyal medya hesabında asistanın açık olup olmadığı (Sohbetler'deki AI çubuğu bununla görünür).</summary>
public interface ISocialAssistantChannelState
{
    Task<bool> IsAiEnabledAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asistanın yazışmada öğrendikleri (ad, telefon, izinler, puan), Sohbetler'de konuşmanın yanında gösterilmek üzere; yoksa boş.
    /// </summary>
    Task<IReadOnlyList<SocialAssistantInfoItem>> GetCustomerInfoAsync(Guid conversationId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Cevap bekleyen sosyal medya mesajlarına asistanın cevabı (zamanlanmış iş çağırır). Cevaplanan konuşma sayısını döner.
/// </summary>
public interface ISocialAssistantReplyRunner
{
    Task<int> RunAsync(CancellationToken cancellationToken = default);
}
