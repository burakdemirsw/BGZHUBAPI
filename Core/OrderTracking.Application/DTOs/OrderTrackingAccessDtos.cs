using System;

namespace OrderTracking.Application.DTOs;

/// <summary>
/// Müşterinin siparişi doğruladığını gösteren erişim anahtarının istek başlığı. Sipariş detayı, iade talepleri, iade açma,
/// iade kargosu, kampanya ve değişim seçenekleri uçları bu başlık olmadan çalışmaz (bağlantı uçları kendi anahtarıyla çalışır).
/// </summary>
public static class OrderTrackingAccessHeader
{
    public const string Name = "X-Order-Access";
}

/// <summary>Doğrulamadan dönen erişim anahtarı ve geçerlilik bitişi (UTC).</summary>
public sealed record OrderTrackingAccessToken(string Token, DateTime ExpireDate);

/// <summary>
/// Doğrulama (SMS kodu ya da telefon) başarılı: siparişin tüm bilgileri ve sonraki isteklerde
/// <see cref="OrderTrackingAccessHeader.Name"/> başlığında gönderilecek erişim anahtarı.
/// </summary>
public sealed record OrderTrackingVerifiedResponse(
    OrderTrackingDetailResponse Order,
    string AccessToken,
    DateTime AccessExpireDate);
