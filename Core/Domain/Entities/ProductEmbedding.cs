using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Ürün görselinin embedding vektörünü tutar (Qdrant referansı).
    /// </summary>
    public class ProductEmbedding : BaseEntity
    {
        public Guid ProductId { get; set; }
        public virtual Product Product { get; set; } = null!;

        /// <summary>
        /// Hangi şirkete ait?
        /// </summary>
        public Guid CompanyId { get; set; }
        public virtual Company? Company { get; set; }

        /// <summary>
        /// Qdrant'taki point ID.
        /// </summary>
        public Guid QdrantPointId { get; set; }

        /// <summary>
        /// Embedding boyutu (CLIP: 512).
        /// </summary>
        public int EmbeddingDimension { get; set; } = 512;

        /// <summary>
        /// Kullanılan model versiyonu.
        /// </summary>
        public string ModelVersion { get; set; } = string.Empty;

        /// <summary>
        /// Embedding oluşturulma tarihi.
        /// </summary>
        public DateTime EmbeddedAt { get; set; }
    }
}
