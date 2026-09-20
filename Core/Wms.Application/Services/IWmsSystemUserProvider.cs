using System;
using System.Threading;
using System.Threading.Tasks;

namespace Wms.Application.Services
{
    /// <summary>
    /// WMS kayıtlarının sahibini çözer. Audit kolonları (CreatedUserId / LastUpdatedUserId)
    /// NOT NULL olduğu için hiçbir kayıt kullanıcısız yazılamaz; oturum kullanıcısı olmayan
    /// arka plan işleri (senkron, webhook) sistem kullanıcısını kullanır.
    /// </summary>
    public interface IWmsSystemUserProvider
    {
        /// <summary>
        /// Oturum kullanıcısını doğrular; yoksa sistem kullanıcısını (dbo.Users'taki en eski kullanıcı) döner.
        /// Hiç kullanıcı yoksa <c>WmsErrors.UserContextMissing</c> fırlatır.
        /// </summary>
        Task<Guid> ResolveAsync(Guid? userId, CancellationToken cancellationToken = default);
    }
}
