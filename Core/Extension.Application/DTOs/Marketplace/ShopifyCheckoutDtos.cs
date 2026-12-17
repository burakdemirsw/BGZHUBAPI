using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>Shopify'da iletişim bilgisi girilip tamamlanmamış ödeme (abandoned checkout).</summary>
/// <param name="Id">Shopify'ın sayısal kimliği (gid'in sonu).</param>
/// <param name="Name">Mağaza panelinde görünen numarası ("#123…").</param>
/// <param name="CompletedAt">Müşteri tamamladıysa tamamladığı an; tamamlamadıysa null.</param>
/// <param name="CustomerId">Müşterinin sayısal kimliği; taslak siparişten ya da uygulamadan gelen ödemede null.</param>
/// <param name="CheckoutUrl">Müşterinin kaldığı yerden devam ettiği adres; yalnız tek kayıt okunurken dolar, izin yoksa null.</param>
public sealed record ShopifyCheckout(
    string Id,
    string? Name,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    string? CustomerId,
    string? CustomerName,
    string? Email,
    string? PhoneNumber,
    decimal TotalPrice,
    string? CurrencyCode,
    string? CheckoutUrl);
