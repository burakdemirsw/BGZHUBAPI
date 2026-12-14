using System;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>Sitede açılacak hediye çeki (tutar indirimi). Yalnız siparişin üyesi, bir kez kullanabilir.</summary>
/// <param name="OrderNumber">İade edilen sipariş; çekin sahibi (üye) buradan bulunur.</param>
/// <param name="ValidUntil">Son kullanma günü (Türkiye saati).</param>
public sealed record OrderGiftVoucherRequest(
    string OrderNumber,
    decimal Amount,
    DateTime ValidUntil);

/// <summary>Sitede açılan ve tutarı siteden geri okunarak doğrulanan hediye çeki.</summary>
public sealed record OrderGiftVoucherResult(string Code, decimal Amount);
