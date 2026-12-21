using System;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.SocialAssistant;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Delivery;
using Storefront.Persistance.Concretes.Services.Geography;
using Storefront.Persistance.Concretes.Services.OrderStatus;
using Storefront.Persistance.Concretes.Services.ProductAlert;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Ortak servisler (ürün araçları, teslim tahmini, birlikte alınanlar, talep, kupon, haber verme, sipariş işlemleri, tahmini görsel)
/// mağazayı ve ayarı widget'tan okur. Sosyal Medya AI Asistanı'nın widget'ı yoktur: ayarlarından bellekte kurulur, kaydedilmez. Özelliklerin
/// ayrıntısı (teslim süreleri, kupon, iptal edilebilir durumlar, SMS terminalleri, birlikte alınan ürünler) aynı sitenin Web Sitesi
/// AI Asistanı kaydından alınır (tahmini görselin günlük sınırı da); özelliğin sosyal medyada açık olup olmadığı sosyal medya ayarındadır.
/// Sohbetten sipariş ancak sitede de açıksa açılır; ödeme yöntemleri, kargo, havale bilgisi ve havale takibi sitedeki asistanınkidir.
/// Siparişte telefon her zaman SMS koduyla doğrulanır (mesajlaşmada başkasının numarası kolayca yazılabilir).
/// </summary>
internal static class SocialAssistantWidgets
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <param name="storefront">Aynı sitenin Web Sitesi AI Asistanı (<see cref="FindStorefrontAsync"/>); yoksa ayrıntısı oradan gelen özellikler kapalıdır.</param>
    public static StorefrontWidget Build(SocialAssistantSetting setting, string? domain, StorefrontWidget? storefront = null)
    {
        var widget = new StorefrontWidget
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
            IsLeadFormEnabled = setting.IsLeadEnabled,
            IsPrivacyConsentRequired = setting.IsPrivacyConsentRequired,
            PrivacyNoticeUrl = setting.PrivacyNoticeUrl ?? storefront?.PrivacyNoticeUrl,
            IsOrderEnabled = false,
            IsActive = true,
        };
        // Ayrıntısı Web Sitesi AI Asistanı'nda olan özellikler: ancak ürünler aynı siteden okunuyorsa.
        if (storefront is null || setting.CompanyExtensionId is null || storefront.CompanyExtensionId != setting.CompanyExtensionId)
            return widget;

        if (setting.IsDeliveryEstimateEnabled)
            widget.DeliveryEstimateJson = JsonSerializer.Serialize(StorefrontDeliveryEstimateRules.GetSettings(storefront) with { IsEnabled = true }, Json);
        if (setting.IsProductPairingEnabled && storefront.IsProductPairingEnabled)
        {
            widget.IsProductPairingEnabled = true;
            widget.ProductPairsDate = storefront.ProductPairsDate;
            widget.ProductPairsOrderCount = storefront.ProductPairsOrderCount;
        }
        if (setting.IsCouponEnabled && !string.IsNullOrWhiteSpace(storefront.CouponCode))
        {
            widget.IsCouponEnabled = true;
            widget.IsCouponForUndecided = true;
            widget.CouponCode = storefront.CouponCode;
            widget.CouponDiscountType = storefront.CouponDiscountType;
            widget.CouponMinCartTotal = storefront.CouponMinCartTotal;
        }
        // Haber sitedeki yolla gider: SMS terminali seçiliyse SMS, e-posta açıksa e-posta da (terminal o zaman gerekmez).
        if ((setting.IsStockAlertEnabled || setting.IsPriceAlertEnabled) && StorefrontProductAlertRules.Channel(storefront) is not null)
        {
            widget.StockAlertSmsCompanyExtensionId = storefront.StockAlertSmsCompanyExtensionId;
            widget.ProductAlertChannel = storefront.ProductAlertChannel;
            widget.IsStockAlertEnabled = setting.IsStockAlertEnabled;
            widget.IsPriceAlertEnabled = setting.IsPriceAlertEnabled;
        }
        if (setting.IsTryOnEnabled && storefront.IsTryOnEnabled)
        {
            widget.IsTryOnEnabled = true;
            widget.TryOnDailyLimit = storefront.TryOnDailyLimit;
            widget.IsTryOnPhotoRequired = storefront.IsTryOnPhotoRequired;
        }
        if (setting.IsOrderEnabled && HasOrdering(storefront))
        {
            widget.IsOrderEnabled = true;
            widget.IsPhoneVerificationEnabled = true;
            widget.Title = storefront.Title;
            widget.BankTransferInfo = storefront.BankTransferInfo;
            widget.ShippingCompanyExternalId = storefront.ShippingCompanyExternalId;
            widget.ShippingFee = storefront.ShippingFee;
            widget.FreeShippingMinTotal = storefront.FreeShippingMinTotal;
            widget.OrderSourceName = storefront.OrderSourceName;
            widget.IsTransferFollowUpEnabled = storefront.IsTransferFollowUpEnabled;
            widget.IsTransferSmsEnabled = storefront.IsTransferSmsEnabled;
            widget.TransferReminderHours = storefront.TransferReminderHours;
            // Kampanya SMS'i izni sitedeki sepet hatırlatmasınındır; sosyal medyada sepet hatırlatması yoktur.
            widget.IsAdvertSmsConsentAsked = false;
        }
        if ((setting.IsOrderReturnEnabled || setting.IsOrderCancelEnabled) && storefront.OrderStatusSmsCompanyExtensionId is { } orderSms)
        {
            widget.IsOrderStatusEnabled = true;
            widget.IsPhoneVerificationEnabled = true;
            widget.OrderStatusSmsCompanyExtensionId = orderSms;
            if (setting.IsOrderReturnEnabled)
            {
                // Sitede ikisi de kapalıysa (asistan yalnız sosyal medyada iade alıyor) talep iadedir.
                widget.IsOrderExchangeEnabled = storefront.IsOrderExchangeEnabled;
                widget.IsOrderReturnEnabled = storefront.IsOrderReturnEnabled || !storefront.IsOrderExchangeEnabled;
            }
            if (setting.IsOrderCancelEnabled)
            {
                widget.IsOrderCancelEnabled = true;
                widget.OrderCancelMode = storefront.OrderCancelMode;
                widget.OrderCancelStatusCodes = storefront.OrderCancelStatusCodes;
            }
        }
        return widget;
    }

    /// <summary>Sitedeki asistan sohbetten sipariş alıyor (satış çalışma şekli); ödeme yöntemleri ve kargo onun ayarındadır.</summary>
    private static bool HasOrdering(StorefrontWidget? storefront)
        => storefront is { IsOrderEnabled: true, AssistantMode: StorefrontCodes.AssistantModes.Sales };

    /// <summary>Ürünlerin okunduğu sitenin Web Sitesi AI Asistanı; site seçilmediyse ya da sitede asistan yoksa null.</summary>
    public static Task<StorefrontWidget?> FindStorefrontAsync(
        IStorefrontRepository<StorefrontWidget> widgetRepository, SocialAssistantSetting setting, CancellationToken cancellationToken)
        => setting.CompanyExtensionId is { } siteId
            ? widgetRepository.GetWhere(w => w.CompanyId == setting.CompanyId && w.CompanyExtensionId == siteId, tracking: false).FirstOrDefaultAsync(cancellationToken)
            : Task.FromResult<StorefrontWidget?>(null);

    /// <summary>Ayar ekranı: özelliklerin Web Sitesi AI Asistanı'nda hazır olan ayrıntıları.</summary>
    public static SocialAssistantSharedSettings Describe(StorefrontWidget? storefront)
    {
        var returnKinds = new StorefrontWidget
        {
            IsOrderExchangeEnabled = storefront?.IsOrderExchangeEnabled ?? false,
            IsOrderReturnEnabled = storefront is null || storefront.IsOrderReturnEnabled || !storefront.IsOrderExchangeEnabled,
        };
        return new SocialAssistantSharedSettings(
            storefront is not null,
            storefront is not null && StorefrontProvinces.Find(StorefrontDeliveryEstimateRules.GetSettings(storefront).OriginCity) is not null,
            storefront is { IsProductPairingEnabled: true, ProductPairsDate: not null },
            !string.IsNullOrWhiteSpace(storefront?.CouponCode),
            storefront?.StockAlertSmsCompanyExtensionId is not null,
            storefront?.OrderStatusSmsCompanyExtensionId is not null,
            StorefrontReturnKinds.Title(returnKinds),
            storefront?.PrivacyNoticeUrl,
            storefront?.IsTryOnEnabled ?? false,
            storefront?.IsTryOnPhotoRequired ?? false,
            HasOrdering(storefront),
            storefront is null ? null : StorefrontProductAlertRules.Channel(storefront));
    }
}
