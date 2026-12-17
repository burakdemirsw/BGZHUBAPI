using System;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Tarayıcıdan base64 gelen dosya ("data:image/jpeg;base64,..." başlığı da olabilir).</summary>
internal static class StorefrontBase64
{
    private const string DataUriMarker = "base64,";

    /// <summary>Dosyanın baytları; boşsa ya da base64 değilse null. Boyut çözülmeden önce denetlenir (isTooLarge).</summary>
    public static byte[]? Decode(string? base64, int maxBytes, out bool isTooLarge)
    {
        var text = WithoutHeader(base64);

        // base64'te her 4 karakter 3 bayttır.
        isTooLarge = (long)text.Length * 3 / 4 > maxBytes;
        if (isTooLarge)
            return null;

        return DecodeText(text);
    }

    /// <summary>Dosyanın yalnız ilk baytları (en az count, dosya daha kısaysa tamamı); boşsa ya da base64 değilse null.</summary>
    public static byte[]? DecodeHead(string? base64, int count)
    {
        var text = WithoutHeader(base64);
        return DecodeText(text[..Math.Min(text.Length, (count + 2) / 3 * 4)]);
    }

    private static ReadOnlySpan<char> WithoutHeader(string? base64)
    {
        var text = base64.AsSpan().Trim();
        var marker = text.IndexOf(DataUriMarker, StringComparison.OrdinalIgnoreCase);
        return marker >= 0 ? text[(marker + DataUriMarker.Length)..] : text;
    }

    private static byte[]? DecodeText(ReadOnlySpan<char> text)
    {
        var data = new byte[text.Length * 3 / 4 + 3];
        return Convert.TryFromBase64Chars(text, data, out var length) && length > 0 ? data.AsSpan(0, length).ToArray() : null;
    }
}
