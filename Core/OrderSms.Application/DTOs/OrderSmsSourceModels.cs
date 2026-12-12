using System;

namespace OrderSms.Application.DTOs;

/// <summary>
/// E-ticaret sitesinden okunan siparişin SMS için gereken, sağlayıcıdan bağımsız hali. Her site uyarlayıcısı
/// (<c>IOrderSmsOrderSource</c>) kendi siparişini buna çevirir; gönderim akışı yalnız bu modeli tanır.
/// Tarihler UTC'dir.
/// </summary>
/// <param name="ExternalOrderId">Sitedeki sipariş kimliği (Ticimax sipariş ID).</param>
/// <param name="ProviderStatusCode">Sitenin durum kodu metin olarak; SMS metni bu duruma göre seçilir.</param>
/// <param name="PhoneNumber">SMS gidecek numara (ham); doğrulama ve biçim gönderimde yapılır.</param>
/// <param name="ChannelName">Siparişin siteye nereden geldiği (Ticimax SiparisKaynagi: TicimaxWeb, NativeIOS, Trendyol …); yazmıyorsa null.</param>
/// <param name="CargoCode">Sitedeki kargo firmasının kimliği (Ticimax KargoFirmaID); kargo eşlemesi bununla yapılır.</param>
public sealed record OrderSmsSourceOrder(
    string OrderNumber,
    string? ExternalOrderId,
    DateTime? OrderDate,
    string ProviderStatusCode,
    string? ProviderStatusName,
    DateTime? StatusChangedDate,
    string? ChannelName,
    string? CustomerName,
    string? PhoneNumber,
    decimal? TotalAmount,
    string? CurrencyCode,
    string? CargoCode,
    string? CargoName,
    string? TrackingNumber,
    string? TrackingUrl);
