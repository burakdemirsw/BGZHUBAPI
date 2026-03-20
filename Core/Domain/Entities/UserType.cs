using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Kullanıcı tipi (Admin, Manager, Agent, Viewer)
    /// </summary>
    public class UserType : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }
}
