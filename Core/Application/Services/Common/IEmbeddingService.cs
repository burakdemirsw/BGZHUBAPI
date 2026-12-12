using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// ONNX Runtime ile görsel embedding üretimi servisi.
    /// </summary>
    public interface IEmbeddingService
    {
        /// <summary>
        /// Stream'den görsel embedding vektörü üretir.
        /// </summary>
        /// <param name="imageStream">Görsel stream'i.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>L2 normalize edilmiş float[512] vektör.</returns>
        Task<float[]> GenerateEmbeddingAsync(Stream imageStream, CancellationToken ct = default);

        /// <summary>
        /// URL'den görsel indirip embedding üretir.
        /// </summary>
        /// <param name="imageUrl">Görsel URL'i.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>L2 normalize edilmiş float[512] vektör.</returns>
        Task<float[]> GenerateEmbeddingFromUrlAsync(string imageUrl, CancellationToken ct = default);

        /// <summary>
        /// Birden fazla URL'den paralel olarak embedding üretir.
        /// </summary>
        /// <param name="imageUrls">Görsel URL listesi.</param>
        /// <param name="maxConcurrency">Maksimum paralel işlem sayısı (varsayılan: 10).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>URL ve embedding çiftleri. Başarısız olanlar null döner.</returns>
        Task<Dictionary<string, float[]?>> GenerateEmbeddingsFromUrlsAsync(
            IEnumerable<string> imageUrls,
            int maxConcurrency = 10,
            CancellationToken ct = default);

        /// <summary>
        /// Byte array'den embedding üretir.
        /// </summary>
        /// <param name="imageBytes">Görsel byte'ları.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>L2 normalize edilmiş float[512] vektör.</returns>
        Task<float[]> GenerateEmbeddingFromBytesAsync(byte[] imageBytes, CancellationToken ct = default);

        /// <summary>
        /// Model dosyası sunucuda var mı; yoksa embedding üretilemez.
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>
        /// Embedding boyutunu döner (CLIP: 512).
        /// </summary>
        int EmbeddingDimension { get; }

        /// <summary>
        /// Model versiyon bilgisi.
        /// </summary>
        string ModelVersion { get; }
    }
}
