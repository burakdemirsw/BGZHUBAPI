using Domain.Entities.Common;

namespace Domain.Entities
{
    public class QdrantSetting : BaseEntity
    {
        public string Host { get; set; }
        public int Port { get; set; }
        public string ApiKey { get; set; }
        public bool UseHttps { get; set; }
        public string CollectionName { get; set; }
        public int EmbeddingDimension { get; set; }
        public bool IsActive { get; set; }
        public bool IsBlocked { get; set; }
    }
}
