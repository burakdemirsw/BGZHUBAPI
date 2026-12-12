#nullable enable

using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Yayın bildirimlerinin (yapılan / başarısız yayın, reddedilen istek) alıcısı (dbo.DeployNotifyEmails).
    /// </summary>
    public class DeployNotifyEmail : BaseEntity
    {
        public string Email { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
    }
}
