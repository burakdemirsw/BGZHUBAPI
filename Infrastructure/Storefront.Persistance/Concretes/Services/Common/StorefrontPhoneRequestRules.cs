using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Ziyaretçinin ad soyadı ve telefonu ne zaman istenir: sohbetten önce (zorunlu), ilk cevaptan sonra (isteğe bağlı, yetkiliye
/// bildirmede zorunlu) ya da yalnız siparişte. Siparişin iletişim formu her durumda telefon ister.
/// </summary>
internal static class StorefrontPhoneRequestRules
{
    /// <summary>
    /// "Sohbetten önce telefon" açık ve oturumda telefon yok: ziyaretçi önce başlangıç formunu doldurmalı. Ad soyad aynı
    /// formdadır; yalnız adı eksik olan (eski) oturum durdurulmaz.
    /// </summary>
    public static bool IsRequiredBeforeChat(StorefrontWidget widget, StorefrontChatSession session)
        => widget.IsPhoneRequiredBeforeChat && string.IsNullOrEmpty(session.VisitorPhone);

    /// <summary>Telefon ilk cevaptan sonra isteniyor ve ziyaretçiye ulaşılacak bir numara henüz yok.</summary>
    public static bool IsAskedAfterAnswer(StorefrontWidget widget, StorefrontChatSession session)
        => widget is { IsPhoneAskedAfterAnswer: true, IsPhoneRequiredBeforeChat: false } && !session.IsBlocked && !HasPhone(session);

    /// <summary>Yetkiliye yeni talep telefonsuz iletilmez. Önceden iletilmiş talebin hatırlatması telefon istemez.</summary>
    public static bool IsRequiredForOperator(StorefrontWidget widget, StorefrontChatSession session)
        => session.OperatorRequestedDate is null && IsAskedAfterAnswer(widget, session);

    /// <summary>
    /// Ürün sayfasındaki düğme: mağazanın telefon ayarı ne olursa olsun ad soyad ve telefon alınmadan araç kullanılmaz; mağaza her
    /// araçta kapatabilir (IsSizeFinderContactRequired, IsStockAlertContactRequired, IsCombineContactRequired, IsTryOnContactRequired,
    /// "Ne Zaman Gelir?"de DeliveryEstimateJson.IsContactRequired). Siparişte müşteri kaydı açıldıysa ikisi de bellidir.
    /// </summary>
    public static bool IsContactMissing(StorefrontChatSession session)
        => session.CustomerId is null && (string.IsNullOrWhiteSpace(session.VisitorName) || !HasPhone(session));

    /// <summary>Adı ya da telefonu alınmamış ziyaretçide STOREFRONT_129 fırlatır; widget formu gösterip işlemi yineler.</summary>
    public static void EnsureContact(StorefrontChatSession session)
    {
        if (IsContactMissing(session))
            throw StorefrontErrors.PhoneRequiredBeforeChat;
    }

    /// <summary>Telefon başta girilmemiş olsa da sipariş durumunda doğrulanmış ya da sipariş bilgilerinde yazılmış olabilir.</summary>
    private static bool HasPhone(StorefrontChatSession session)
        => !string.IsNullOrEmpty(session.VisitorPhone) || !string.IsNullOrEmpty(session.VerifiedPhone) || session.CustomerId is not null;
}
