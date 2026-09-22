using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Uygulama-Kullanıcı çapraz tablosu (dbo.ApplicationUsers). Login yalnızca aktif bağı olan uygulamaya izin verir.
    /// </summary>
    public class AppUser : BaseEntity
    {
        public Guid ApplicationId { get; set; }
        public Guid UserId { get; set; }
        public bool IsActive { get; set; }

        public virtual App Application { get; set; } = null!;
        public virtual User User { get; set; } = null!;
    }
}
