using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Qdrant'ta her şirket için açılan collection bilgilerini tutar.
    /// Bir şirketin tüm verileri silinmek istendiğinde ilgili collection silinerek temizlenir.
    /// </summary>
    public class QdrantCollection : BaseEntity
    {
        /// <summary>
        /// Bu collection hangi şirkete ait?
        /// </summary>
        public Guid CompanyId { get; set; }
        public virtual Company? Company { get; set; }

        /// <summary>
        /// Qdrant'taki collection adı (ör: "products_3fa85f64-5717-4562-b3fc-2c963f66afa6").
        /// </summary>
        public string CollectionName { get; set; } = string.Empty;

        /// <summary>
        /// Collection tipi (ör: "products", "knowledge", "documents").
        /// </summary>
        public string CollectionType { get; set; } = string.Empty;

        /// <summary>
        /// Embedding vektör boyutu (ör: 512 CLIP, 1536 OpenAI).
        /// </summary>
        public int EmbeddingDimension { get; set; } = 512;

        /// <summary>
        /// Collection'daki toplam point sayısı (cache amaçlı).
        /// </summary>
        public long PointCount { get; set; }

        public bool IsActive { get; set; } = true;
        public bool IsBlocked { get; set; }
    }
}
