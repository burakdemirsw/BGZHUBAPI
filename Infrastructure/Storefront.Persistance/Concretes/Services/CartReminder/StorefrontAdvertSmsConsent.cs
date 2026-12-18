using System;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.CartReminder;

/// <summary>
/// Ziyaretçinin kampanya ve hatırlatma SMS'i izni. İzin oturumda, izin verilen numarayla birlikte tutulur; işaretlenmeyen kutu
/// önceki izni kaldırmaz, kaldırma <see cref="StorefrontCartResumeService.StopAsync"/> iledir.
/// </summary>
internal static class StorefrontAdvertSmsConsent
{
    /// <summary>
    /// Formlarda izin sorulur mu: sohbetten sipariş alınıyor, izni kullanan özellik (sepet hatırlatması) açık, SMS terminali seçili ve
    /// mağaza izni sormayı kapatmamış (<see cref="StorefrontWidget.IsAdvertSmsConsentAsked"/>). Kapalıyken önceki izinler geçerlidir.
    /// </summary>
    public static bool IsAsked(StorefrontWidget widget)
        => widget is { IsOrderEnabled: true, IsCartReminderEnabled: true, StockAlertSmsCompanyExtensionId: not null, IsAdvertSmsConsentAsked: true };

    public static void Accept(StorefrontChatSession session, string phone)
    {
        session.AdvertSmsPhone = phone;
        session.AdvertSmsConsentDate = DateTime.UtcNow;
    }

    public static void Withdraw(StorefrontChatSession session)
    {
        session.AdvertSmsPhone = null;
        session.AdvertSmsConsentDate = null;
    }
}
