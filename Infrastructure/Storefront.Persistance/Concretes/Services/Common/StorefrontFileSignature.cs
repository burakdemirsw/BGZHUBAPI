using System;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Sohbete gönderilen dosyanın türünü (resim ya da PDF) ilk baytlarından anlar. Sohbetin gösteremediği resimler (iPhone'un HEIC'i, GIF, TIFF) ve bozuk
/// fotoğraflar da resimdir: yalnız reddedilir, göndereni engellenmez.
/// </summary>
internal static class StorefrontFileSignature
{
    /// <summary>Türü anlamaya yeten bayt sayısı.</summary>
    public const int Length = 12;

    /// <summary>Bazı programlar PDF'in başına birkaç görünmez bayt yazar.</summary>
    public static bool IsPdf(ReadOnlySpan<byte> head) => head[..Math.Min(head.Length, Length)].IndexOf("%PDF"u8) >= 0;

    public static bool IsImage(ReadOnlySpan<byte> head)
        => head.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])          // JPEG
            || head.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) // PNG
            || head.StartsWith("GIF8"u8)
            || head.StartsWith("BM"u8)
            || head.StartsWith("II*\0"u8)                                    // TIFF ve fotoğraf makinelerinin ham dosyaları
            || head.StartsWith("MM\0*"u8)
            || head.StartsWith((ReadOnlySpan<byte>)[0x00, 0x00, 0x01, 0x00]) // ICO
            || (head.Length >= Length && head.StartsWith("RIFF"u8) && head[8..].StartsWith("WEBP"u8))
            || (head.Length >= Length && head[4..].StartsWith("ftyp"u8) && IsImageBrand(head.Slice(8, 4)));

    /// <summary>HEIC / AVIF, MP4 ile aynı kabı kullanır; ayıran bu dört harftir.</summary>
    private static bool IsImageBrand(ReadOnlySpan<byte> brand)
        => brand.StartsWith("hei"u8) || brand.StartsWith("hev"u8) || brand.StartsWith("avi"u8)
            || brand.SequenceEqual("mif1"u8) || brand.SequenceEqual("msf1"u8);
}
