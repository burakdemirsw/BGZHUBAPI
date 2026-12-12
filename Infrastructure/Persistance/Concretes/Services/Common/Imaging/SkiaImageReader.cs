#nullable enable

using SkiaSharp;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Görsel dosyasını okur (SkiaSharp): biçimi ve boyutu çözmeden önce denetler, telefonun yan kaydettiği fotoğrafı
    /// düzeltir, istenen boyutta ve saydam yerleri beyaz olan piksel üretir.
    /// </summary>
    internal static class SkiaImageReader
    {
        /// <summary>Küçük dosyada dev boyut bildiren görsel belleği doldurmasın (yaklaşık 50 megapiksel).</summary>
        private const long MaxPixels = 50_000_000;

        /// <summary>Küçültürken kenarların tırtıklanmaması için ara boyutlardan (mipmap) örneklenir.</summary>
        private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

        /// <summary>
        /// Görseli yönü düzeltilmiş olarak çözer. Yalnız fotoğraf biçimleri (JPEG / PNG / WebP) okunur; dosya bozuksa,
        /// biçimi başkaysa ya da boyutu sınırı aşıyorsa null döner.
        /// </summary>
        public static SKBitmap? Decode(byte[] data)
        {
            using var encoded = SKData.CreateCopy(data);
            using var codec = SKCodec.Create(encoded);
            if (codec is null
                || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
                return null;

            var size = codec.Info;
            if (size.Width <= 0 || size.Height <= 0 || (long)size.Width * size.Height > MaxPixels)
                return null;

            var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
            var bitmap = new SKBitmap(info);
            // Yarım inmiş dosya da reddedilir: eksik kısmı boş çizilmiş görsel yanlış sonuç verir.
            if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
            {
                bitmap.Dispose();
                return null;
            }

            return Orient(bitmap, codec.EncodedOrigin);
        }

        /// <summary>
        /// Görselin verilen bölümünü istenen boyuta çizer; saydam yerler beyaz olur. Piksel sırası RGBA'dır.
        /// Yeniden çizilen görselde konum, cihaz gibi gömülü bilgiler bulunmaz.
        /// </summary>
        public static SKBitmap Render(SKBitmap source, SKRectI region, int width, int height)
        {
            var target = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque, SKColorSpace.CreateSrgb()));
            using var canvas = new SKCanvas(target);
            canvas.Clear(SKColors.White);
            using var image = SKImage.FromBitmap(source);
            canvas.DrawImage(image, region, new SKRect(0, 0, width, height), Sampling);
            return target;
        }

        /// <summary>Dosyada yazan yöne (EXIF) göre görseli çevirir; kaynağı kapatır.</summary>
        private static SKBitmap Orient(SKBitmap bitmap, SKEncodedOrigin origin)
        {
            if (origin is SKEncodedOrigin.TopLeft)
                return bitmap;

            using (bitmap)
            {
                var isSideways = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
                    or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
                var width = isSideways ? bitmap.Height : bitmap.Width;
                var height = isSideways ? bitmap.Width : bitmap.Height;

                var oriented = new SKBitmap(bitmap.Info.WithSize(width, height));
                using var canvas = new SKCanvas(oriented);
                canvas.SetMatrix(OriginMatrix(origin, width, height));
                using var image = SKImage.FromBitmap(bitmap);
                canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
                return oriented;
            }
        }

        /// <summary>Kaydedilen pikseli doğru yerine taşıyan dönüşüm; genişlik ve yükseklik düzeltilmiş görselinkidir.</summary>
        private static SKMatrix OriginMatrix(SKEncodedOrigin origin, int width, int height) => origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, width, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, width, -1, 0, height, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, height, 0, 0, 1),
            _ => SKMatrix.Identity,
        };
    }
}
