using System;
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
}

/// <summary>Bir sosyal medya hesabında asistanın açık olup olmadığı (Sohbetler'deki AI çubuğu bununla görünür).</summary>
public interface ISocialAssistantChannelState
{
    Task<bool> IsAiEnabledAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Cevap bekleyen sosyal medya mesajlarına asistanın cevabı (zamanlanmış iş çağırır). Cevaplanan konuşma sayısını döner.
/// </summary>
public interface ISocialAssistantReplyRunner
{
    Task<int> RunAsync(CancellationToken cancellationToken = default);
}
