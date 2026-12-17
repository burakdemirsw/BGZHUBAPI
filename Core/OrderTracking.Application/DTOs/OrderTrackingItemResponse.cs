using System.Collections.Generic;

namespace OrderTracking.Application.DTOs;

/// <summary>
/// Siparişin bir ürün satırı. İade talebi ekranı iade edilecek ürünleri bu listeden seçtirir.
///
/// Tutarlar müşteriye gösterildiği için <paramref name="UnitPrice"/> ve <paramref name="TotalAmount"/>
/// <b>KDV dahildir</b>; sağlayıcıdan gelen KDV hariç değerler karşılaştırma için
/// <paramref name="UnitPriceExcludingVat"/> / <paramref name="TotalAmountExcludingVat"/> alanlarındadır.
///
/// İade bir kez yapılır, adet bazındadır: <paramref name="ClaimedQuantity"/> satırın iptal edilmemiş
/// taleplere girmiş adedidir (talebin açık, kabul ya da red olması fark etmez), <paramref name="ReturnableQuantity"/>
/// yeni talepte seçilebilecek kalan adettir (satın alınan − talep edilen, en az 0). 2 adetlik satırın
/// 1'i iade edildiyse kalan 1 adet için yeni talep açılabilir. Ürün şirketin iade edilemeyen ürünlerindense
/// <paramref name="IsReturnable"/> false, kalan adet 0'dır.
///
/// <paramref name="LineId"/> sağlayıcıdaki satır kimliğidir (Ticimax'ta sayı, ikas'ta metin); iade talebinde
/// <c>ExternalClaimLineId</c> olarak geri gönderilir.
/// </summary>
public sealed record OrderTrackingItemResponse(
    string LineId,
    string? ProductName,
    string? StockCode,
    string? Barcode,
    double Quantity,
    double UnitPrice,
    double TotalAmount,
    double VatRate,
    double VatAmount,
    double UnitPriceExcludingVat,
    double TotalAmountExcludingVat,
    string? ImageUrl,
    int StatusCode,
    string? StatusName,
    List<string> Options,
    int ClaimedQuantity,
    int ReturnableQuantity,
    bool IsReturnable = true);
