#nullable enable

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Görsel vektör veritabanının bağlantısı; appsettings → "Qdrant". <see cref="Host"/> boşsa resimle arama kapalıdır.
    /// </summary>
    public sealed class QdrantOptions
    {
        public const string SectionName = "Qdrant";

        /// <summary>Sunucu adı ya da IP (şema ve port olmadan).</summary>
        public string? Host { get; set; }

        /// <summary>gRPC portu.</summary>
        public int Port { get; set; } = 6334;

        public bool UseHttps { get; set; }
        public string? ApiKey { get; set; }
        public int TimeoutSeconds { get; set; } = 10;
    }
}
