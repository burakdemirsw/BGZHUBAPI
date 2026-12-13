using System;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Tarayıcıdan base64 gelen dosya ("data:image/jpeg;base64,..." başlığı da olabilir).</summary>
internal static class StorefrontBase64
{
    private const string DataUriMarker = "base64,";

    /// <summary>Dosyanın baytları; boşsa ya da base64 değilse null. Boyut çözülmeden önce denetlenir (isTooLarge).</summary>
    public static byte[]? Decode(string? base64, int maxBytes, out bool isTooLarge)
    {
        var text = base64.AsSpan().Trim();
        var marker = text.IndexOf(DataUriMarker, StringComparison.OrdinalIgnoreCase);
        if (marker >= 0)
            text = text[(marker + DataUriMarker.Length)..];

        // base64'te her 4 karakter 3 bayttır.
        isTooLarge = (long)text.Length * 3 / 4 > maxBytes;
        if (isTooLarge)
            return null;

        var data = new byte[text.Length * 3 / 4 + 3];
        return Convert.TryFromBase64Chars(text, data, out var length) && length > 0 ? data.AsSpan(0, length).ToArray() : null;
    }
}
