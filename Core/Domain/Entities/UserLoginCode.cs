using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// İki adımlı girişte kullanıcının e-postasına gönderilen kod (dbo.UserLoginCodes). Kodun kendisi saklanmaz, yalnız
    /// özeti tutulur. Kaydın Id'si, şifresi doğrulanmış yarım kalan girişi temsil eder.
    /// </summary>
    public class UserLoginCode : BaseEntity
    {
        public Guid UserId { get; set; }

        /// <summary>Kodun HMAC-SHA256 özeti (Base64).</summary>
        public string CodeHash { get; set; } = string.Empty;

        /// <summary>Bu kod için yapılan deneme sayısı.</summary>
        public int AttemptCount { get; set; }

        /// <summary>Kodun geçerlilik bitişi (UTC). Yeni kod gönderilince eskisinin süresi hemen biter.</summary>
        public DateTime ExpireDate { get; set; }

        /// <summary>Kodun kullanıldığı an (UTC); kod bir kez kullanılır.</summary>
        public DateTime? ConsumedDate { get; set; }

        public virtual User User { get; set; } = null!;
    }
}
