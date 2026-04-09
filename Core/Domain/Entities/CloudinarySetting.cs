using Domain.Entities.Common;

namespace Domain.Entities
{
    public class CloudinarySetting : BaseEntity
    {
        public string CloudName { get; set; }
        public string ApiKey { get; set; }
        public string ApiSecret { get; set; }
        public bool IsActive { get; set; }
        public bool IsBlocked { get; set; }
    }
}
