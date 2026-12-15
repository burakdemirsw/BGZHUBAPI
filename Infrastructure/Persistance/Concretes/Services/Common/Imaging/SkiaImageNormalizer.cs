#nullable enable

using System;
using Application.Services;
using SkiaSharp;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public sealed class SkiaImageNormalizer : IImageNormalizer
    {
        private const int JpegQuality = 85;

        /// <inheritdoc />
        public byte[]? ToJpeg(byte[] data, int maxDimension)
        {
            using var source = SkiaImageReader.Decode(data);
            if (source is null)
                return null;

            var scale = Math.Min(1d, (double)maxDimension / Math.Max(source.Width, source.Height));
            var width = Math.Max(1, (int)Math.Round(source.Width * scale));
            var height = Math.Max(1, (int)Math.Round(source.Height * scale));

            using var output = SkiaImageReader.Render(source, new SKRectI(0, 0, source.Width, source.Height), width, height);
            using var jpeg = output.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
            return jpeg?.ToArray();
        }

        /// <inheritdoc />
        public (int Width, int Height)? ReadSize(byte[] data)
        {
            using var source = SkiaImageReader.Decode(data);
            return source is null ? null : (source.Width, source.Height);
        }
    }
}
