using System;
using System.Linq;

namespace OrderTracking.Application.DTOs;

/// <summary>
/// Siparişi okunabilen sağlayıcıların <c>ExtensionDefinitions.Code</c> değerleri. Her kodun bir
/// <c>IOrderTrackingOrderProvider</c> implementasyonu vardır.
/// </summary>
public static class OrderTrackingProviderCodes
{
    public const string Ticimax = "ticimax";

    public const string Ikas = "ikas";

    public const string Shopify = "shopify";

    /// <summary>Sipariş Takip &amp; İade'nin (takip ekranı, sipariş bağlantısı, iade talebi) çalıştığı sağlayıcılar.</summary>
    public static readonly string[] Supported = [Ticimax, Ikas];

    /// <summary>
    /// Siparişi okunabilen bütün sağlayıcılar. Shopify'ın siparişi yalnız site sohbetindeki sipariş durumu ve iptali için
    /// okunur; Sipariş Takip &amp; İade o sitede çalışmaz.
    /// </summary>
    public static readonly string[] Readable = [.. Supported, Shopify];

    public static bool IsSupported(string? code) => Supported.Contains(Normalize(code), StringComparer.Ordinal);

    public static bool IsReadable(string? code) => Readable.Contains(Normalize(code), StringComparer.Ordinal);

    /// <summary>
    /// <c>ExtensionDefinitions.Code</c>'u karşılaştırılabilir hale getirir. Kodlar veritabanında Türkçe büyük harfle
    /// de yazılmış olabilir (ikas: <c>İkas</c>); veritabanı <c>Turkish_CI_AS</c> olduğu için SQL'de eşleşir, ama
    /// .NET'in <c>ToLowerInvariant</c>'ı "İ"yi küçültmez. "İ" ve "ı" önce "i"ye çevrilir, sonra küçük harfe geçilir.
    /// </summary>
    public static string Normalize(string? code) =>
        (code ?? string.Empty).Trim().Replace('İ', 'i').Replace('ı', 'i').ToLowerInvariant();
}
