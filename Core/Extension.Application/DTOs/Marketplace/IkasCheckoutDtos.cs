using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>ikas'ta müşterinin ödeme adımına geçtiği sepet (checkout). Sipariş numarası yalnız tamamlanınca oluşur.</summary>
/// <param name="LastActivityDate">Müşterinin sepetteki son hareketi (UTC).</param>
/// <param name="IsCompleted">Sepet siparişe dönüştü.</param>
/// <param name="IsClosed">Sepet kapatıldı; müşteri artık tamamlayamaz.</param>
/// <param name="CustomerId">ikas'taki müşteri kaydı; müşteri tanınmıyorsa null.</param>
/// <param name="CheckoutUrl">Müşterinin kaldığı yerden devam ettiği ödeme sayfası; mağaza adresi okunamadıysa null.</param>
public sealed record IkasCheckout(
    string Id,
    DateTime LastActivityDate,
    bool IsCompleted,
    bool IsClosed,
    string? CustomerId,
    string? CustomerName,
    string? Email,
    string? PhoneNumber,
    decimal TotalPrice,
    string? CurrencyCode,
    string? CheckoutUrl);
