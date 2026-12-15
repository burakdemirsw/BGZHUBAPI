#nullable enable

namespace Application.Services
{
    /// <summary>
    /// Dışarıdan yüklenen fotoğrafı güvenli ve küçük bir JPEG'e çevirir: yalnız JPEG / PNG / WebP kabul eder, yönünü düzeltir,
    /// küçültür ve konum gibi gömülü bilgileri atar. Yüklenen dosya hiçbir zaman olduğu gibi saklanmaz.
    /// </summary>
    public interface IImageNormalizer
    {
        /// <summary>JPEG baytları; dosya okunabilir bir fotoğraf değilse ya da boyutları aşırı büyükse null.</summary>
        byte[]? ToJpeg(byte[] data, int maxDimension);

        /// <summary>Görselin yönü düzeltilmiş genişliği ve yüksekliği; okunabilir bir fotoğraf değilse null.</summary>
        (int Width, int Height)? ReadSize(byte[] data);
    }
}
