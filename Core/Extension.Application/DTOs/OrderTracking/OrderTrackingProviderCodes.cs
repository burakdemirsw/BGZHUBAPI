namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Siparişi okunabilen sağlayıcıların <c>ExtensionDefinitions.Code</c> değerleri. Sipariş takip ekranı
/// ve sipariş bağlantısı yalnızca bu sağlayıcılarla çalışır; her kodun bir
/// <c>IOrderTrackingOrderProvider</c> implementasyonu vardır.
/// </summary>
public static class OrderTrackingProviderCodes
{
    public const string Ticimax = "ticimax";

    public const string Ikas = "ikas";

    /// <summary>Sipariş okuması desteklenen tüm sağlayıcılar.</summary>
    public static readonly string[] Supported = [Ticimax, Ikas];

    /// <summary>
    /// <c>ExtensionDefinitions.Code</c>'u karşılaştırılabilir hale getirir. Kodlar veritabanında Türkçe büyük harfle
    /// de yazılmış olabilir (ikas: <c>İkas</c>); veritabanı <c>Turkish_CI_AS</c> olduğu için SQL'de eşleşir, ama
    /// .NET'in <c>ToLowerInvariant</c>'ı "İ"yi küçültmez. "İ" ve "ı" önce "i"ye çevrilir, sonra küçük harfe geçilir.
    /// </summary>
    public static string Normalize(string? code) =>
        (code ?? string.Empty).Trim().Replace('İ', 'i').Replace('ı', 'i').ToLowerInvariant();
}
