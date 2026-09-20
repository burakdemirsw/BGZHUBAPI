using System;
using Domain.Entities.Common;

namespace Wms.Domain.Entities.Common
{
    /// <summary>
    /// Tüm WMS entity'lerinin ortak alanları.
    /// <see cref="BaseEntity"/> Id, CreatedDate ve UpdatedDate'i getirir; buraya yalnızca
    /// kaydı oluşturan/güncelleyen kullanıcı eklenir (dbo.Users'a FK verir).
    /// İki alan da zorunludur: oturum kullanıcısı yoksa sistem kullanıcısı yazılır
    /// (<c>IWmsSystemUserProvider</c>), kullanıcısız kayıt açılmaz.
    /// </summary>
    public abstract class WmsBaseEntity : BaseEntity
    {
        public Guid CreatedUserId { get; set; }
        public Guid LastUpdatedUserId { get; set; }
    }
}
