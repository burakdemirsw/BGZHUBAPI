using System.Globalization;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>
/// Eklenti kodu karşılaştırması. dbo.ExtensionDefinitions.Code serbest yazılır ve Türkçe büyük harf içerebilir ("İkas");
/// .NET ToLowerInvariant "İ"yi küçültmediği için kod Türkçe kültürle küçültülür.
/// </summary>
internal static class OrderSmsProviderCode
{
    public static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    public static string Normalize(string? code) => (code ?? string.Empty).Trim().ToLower(TurkishCulture);
}
