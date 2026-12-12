using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// Şirkete ait veriye (pazaryeri bağlantı bilgileri vb.) erişim kontrolü: kullanıcı yalnız kendi şirketinin verisine
    /// erişir; başka şirkete erişim yalnız Sistem Yöneticisi'ne açıktır. Şirket istekte gelse bile token'daki kullanıcıya
    /// göre doğrulanır.
    /// </summary>
    public interface ICompanyAccessService
    {
        /// <summary>Kullanıcı bu şirketin verisine erişemiyorsa <c>AppErrors.CompanyAccessDenied</c> (403) fırlatır.</summary>
        Task EnsureCanAccessCompanyAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>
        /// <paramref name="userId"/> kullanıcısı <paramref name="targetUserId"/> kullanıcısının kaydını yönetebilir mi:
        /// aynı şirket ya da Sistem Yöneticisi. Hedef yoksa <c>AppErrors.UserNotFound</c>, erişemiyorsa
        /// <c>AppErrors.CompanyAccessDenied</c> (403). Şirketi olmayan hedef yalnız Sistem Yöneticisi'ne açıktır.
        /// </summary>
        Task EnsureCanAccessUserAsync(Guid userId, Guid targetUserId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Listeleme / rapor uçlarında hangi şirketin verisine bakılacağını çözer. Sistem Yöneticisi için istenen şirket
        /// döner (boşsa <c>null</c>: bütün şirketler); diğer kullanıcılar için her zaman kendi şirketi döner, başka şirket
        /// isterlerse <c>AppErrors.CompanyAccessDenied</c> (403) fırlatır.
        /// </summary>
        Task<Guid?> ResolveCompanyScopeAsync(Guid userId, Guid? requestedCompanyId, CancellationToken cancellationToken = default);
    }
}
