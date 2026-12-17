using System.Globalization;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>Uygulamanın ortak metin işleri: eklenti kodu karşılaştırması ve kolon boyuna sığdırma.</summary>
internal static class CartReminderText
{
    public static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// Eklenti kodu serbest yazılır ve Türkçe büyük harf içerebilir ("İkas"); ToLowerInvariant "İ"yi küçültmediği için kod Türkçe
    /// kültürle küçültülür.
    /// </summary>
    public static string NormalizeCode(string? code) => (code ?? string.Empty).Trim().ToLower(TurkishCulture);

    public static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Metni kırpar ve <paramref name="maxLength"/> karaktere sığdırır; boşsa null.</summary>
    public static string? Fit(string? value, int maxLength)
    {
        var text = TrimToNull(value);
        return text is null || text.Length <= maxLength ? text : text[..maxLength];
    }
}
