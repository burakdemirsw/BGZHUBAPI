using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Kullanıcıların giriş yapabildiği uygulama (dbo.Applications).
    /// Sınıf adı "Application" değil çünkü kök "Application" namespace'i ile çakışır.
    /// </summary>
    public class App : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }

        public virtual ICollection<AppUser> AppUsers { get; set; } = new List<AppUser>();
    }
}
