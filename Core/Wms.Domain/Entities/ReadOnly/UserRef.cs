using System;

namespace Wms.Domain.Entities.ReadOnly
{
    /// <summary>
    /// Ana sistemin dbo.Users tablosunun WMS tarafındaki salt okunur görünümü.
    /// "Bu sayımı kim yaptı" gibi sorularda kullanıcı adını tek sorguda getirebilmek için map'lenir;
    /// veri kopyalanmaz, yazma yalnızca ana sistemden yapılır.
    /// </summary>
    public class UserRef
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsBlocked { get; set; }

        /// <summary>Sistem kullanıcısı (en eski kayıt) seçiminde kullanılır.</summary>
        public DateTime CreatedDate { get; set; }
    }
}
