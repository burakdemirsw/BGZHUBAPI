using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.RoleUser;

namespace Application.Services
{
    /// <summary>
    /// Kullanıcılara kim rol verip kaldırabilir: Sistem Yöneticisi herkese her rolü; Şirket Yöneticisi yalnız kendi şirketinin
    /// kullanıcılarına, Sistem Yöneticisi rolü dışındakileri. Diğer kullanıcılar rol değiştiremez.
    /// </summary>
    public interface IRoleAssignmentAccessService
    {
        /// <summary>
        /// Kullanıcı bu atamaların hepsini yapabilir mi; biri bile yapılamıyorsa 403 (<c>AppErrors.RoleAssignmentDenied</c>,
        /// <c>SystemAdminRoleProtected</c>, <c>CompanyAccessDenied</c>) fırlatır, hiçbiri yazılmaz.
        /// </summary>
        Task EnsureCanAssignAsync(Guid userId, IReadOnlyCollection<CreateRoleUserRequest> assignments, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kullanıcı var olan atamayı (<paramref name="roleUserId"/>) değiştirebilir / kaldırabilir mi; kural atamadakiyle
        /// aynıdır. Kayıt yoksa <c>AppErrors.RoleUserNotFound</c>.
        /// </summary>
        Task EnsureCanChangeAsync(Guid userId, Guid roleUserId, CancellationToken cancellationToken = default);
    }
}
