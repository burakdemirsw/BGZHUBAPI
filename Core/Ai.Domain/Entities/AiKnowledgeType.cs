using Domain.Entities.Common;

namespace Domain.Entities
{
    public class AiKnowledgeType : BaseEntity
    {
        public string Type { get; set; } = null!;
        public bool IsBlocked { get; set; }
    }
}
