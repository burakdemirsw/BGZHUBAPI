using System;

namespace Domain.Enums;

/// <summary>
/// Müşterinin siparişine nasıl ulaşacağı (kendisinin olduğunu nasıl doğrulayacağı): Sipariş Takip &amp; İade sayfası
/// (<c>order_verify_method</c> ayarı) ve Web Sitesi AI Asistanı'ndaki "Siparişim nerede?" kartı
/// (<c>StorefrontWidget.OrderStatusVerifyMethod</c>). Ayar API'de uygulanır: kapalı yolun ucu hata verir.
/// </summary>
public static class OrderVerifyMethods
{
    /// <summary>Müşteri seçer: SMS kodu ya da siparişteki telefon numarası.</summary>
    public const string Both = "both";

    /// <summary>Yalnız siparişin telefonuna giden SMS kodu.</summary>
    public const string Sms = "sms";

    /// <summary>Yalnız sipariş numarası + siparişteki telefon numarası (SMS gönderilmez).</summary>
    public const string Phone = "phone";

    public static readonly string[] All = [Both, Sms, Phone];

    /// <summary>Bilinen değerse küçük harfli hâli, değilse null.</summary>
    public static string? Normalize(string? value)
        => value?.Trim().ToLowerInvariant() is { } method && Array.IndexOf(All, method) >= 0 ? method : null;

    public static bool AllowsSms(string method) => method is Both or Sms;

    public static bool AllowsPhone(string method) => method is Both or Phone;
}
