using System;
using System.Collections.Generic;
using Storefront.Application.DTOs.Widget;

namespace Storefront.Application.DTOs.SocialAssistant;

/// <summary>
/// Sosyal Medya AI Asistanı'nın Ayarlar ekranı. Sites: ürünlerin okunabileceği siteler (şirketin açık Ticimax / ikas / Shopify
/// eklentileri); Channels: bağlı sosyal medya hesapları ve her birinde AI açık mı. StorefrontDomain: Web Sitesi AI Asistanı'nın
/// alan adı (site adresi boşken ürün bağlantıları onunla tamamlanır). OrderTrackingUrl: seçili sitenin müşteriye açık sipariş takip
/// sayfası (Sipariş Takip &amp; İade o sitede kullanılıyorsa); asistan "siparişim nerede" diyene bu bağlantıyı verir.
/// </summary>
public sealed record SocialAssistantSettingsResponse(
    Guid? CompanyExtensionId,
    string? SiteDomain,
    string AssistantMode,
    bool IsStorefrontKnowledgeShared,
    int CriticalStock,
    string? MessageFooter,
    decimal? MaxAiCostPerChat,
    bool IsPhotoEnabled,
    bool IsVoiceEnabled,
    bool IsCombinationEnabled,
    bool IsOperatorRequestEnabled,
    int ReplyDelaySeconds,
    StorefrontWorkingHoursSettings WorkingHours,
    IReadOnlyList<StorefrontShortcutSetting> Shortcuts,
    IReadOnlyList<SocialAssistantSiteOption> Sites,
    IReadOnlyList<SocialAssistantChannelResponse> Channels,
    string? StorefrontDomain,
    bool IsSaved,
    string? OrderTrackingUrl);

/// <summary>Ürünlerin okunabileceği site. CanUseCombinations: sitede tanımlı kombinler okunabiliyor.</summary>
public sealed record SocialAssistantSiteOption(Guid CompanyExtensionId, string Code, string Name, bool CanUseCombinations);

/// <summary>
/// Bağlı sosyal medya hesabı. Name: hesabın adı ("@magazam"); IsConnected: bağlantı açık; IsAiEnabled: asistan bu hesaba gelen
/// mesajlara cevap yazıyor (AiEnabledDate'ten sonra gelenlere).
/// </summary>
public sealed record SocialAssistantChannelResponse(
    Guid CompanyExtensionId,
    string ChannelCode,
    string Name,
    bool IsConnected,
    bool IsAiEnabled,
    DateTime? AiEnabledDate);

/// <summary>
/// Ayarların kaydı. WorkingHours ve Shortcuts verilmezse kayıtlı değer korunur. CompanyExtensionId boşsa asistan ürün göstermez.
/// </summary>
public sealed record SaveSocialAssistantSettingsRequest(
    Guid? CompanyExtensionId,
    string? SiteDomain,
    string AssistantMode,
    bool IsStorefrontKnowledgeShared,
    int CriticalStock,
    string? MessageFooter,
    decimal? MaxAiCostPerChat,
    bool IsPhotoEnabled,
    bool IsVoiceEnabled,
    bool IsCombinationEnabled,
    bool IsOperatorRequestEnabled,
    int ReplyDelaySeconds,
    StorefrontWorkingHoursSettings? WorkingHours = null,
    IReadOnlyList<StorefrontShortcutSetting>? Shortcuts = null);

/// <summary>Bir hesapta AI'ı açar / kapatır.</summary>
public sealed record SetSocialAssistantChannelRequest(Guid CompanyExtensionId, bool IsAiEnabled);
