using System;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Ortak ürün servisleri (arama, ayrıntı, benzer, kombin, beden, yönlendirme, mesai saatleri) mağazayı widget'tan okur. Sosyal Medya
/// AI Asistanı'nın widget'ı yoktur: ayarlarından bellekte kurulur, kaydedilmez. Sipariş, kupon ve haber özellikleri kapalıdır.
/// </summary>
internal static class SocialAssistantWidgets
{
    public static StorefrontWidget Build(SocialAssistantSetting setting, string? domain) => new()
    {
        Id = setting.Id,
        CompanyId = setting.CompanyId,
        CompanyExtensionId = setting.CompanyExtensionId ?? Guid.Empty,
        AssistantMode = setting.AssistantMode,
        AllowedDomains = domain ?? string.Empty,
        CriticalStock = setting.CriticalStock,
        IsCombinationEnabled = setting.IsCombinationEnabled,
        IsWorkingHoursEnabled = setting.IsWorkingHoursEnabled,
        WorkingHoursJson = setting.WorkingHoursJson,
        OutOfHoursMessage = setting.OutOfHoursMessage,
        ShortcutsJson = setting.ShortcutsJson,
        IsOperatorRequestEnabled = setting.IsOperatorRequestEnabled,
        IsPhotoEnabled = setting.IsPhotoEnabled,
        IsVoiceEnabled = setting.IsVoiceEnabled,
        MessageFooter = setting.MessageFooter,
        MaxAiCostPerChat = setting.MaxAiCostPerChat,
        IsOrderEnabled = false,
        IsActive = true,
    };
}
