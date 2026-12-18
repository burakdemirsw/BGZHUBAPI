#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Application.Repositories;
using Domain.Entities;

namespace Persistance.Concretes.Services
{
    /// <summary>Bildirimin alıcıları: şirketin aktif kullanıcılarından rolünde bildirimin menüsü bulunanlar (cihazında bildirim açık olmasa da).</summary>
    internal static class NotificationRecipients
    {
        /// <summary>
        /// Menülerden birine yetkili kullanıcılar. Menü adresi yetki kontrolündeki gibi başında / olan ve olmayan biçimiyle eşlenir.
        /// </summary>
        public static IQueryable<User> Query(
            IUserRepository userRepository, IRoleMenuRepository roleMenuRepository, Guid companyId, IEnumerable<string> menuUrls)
        {
            var urls = menuUrls
                .Select(u => u.TrimStart('/').ToLowerInvariant())
                .Distinct()
                .SelectMany(u => new[] { u, "/" + u })
                .ToList();
            var roleIds = roleMenuRepository
                .GetWhere(rm => !rm.IsBlocked && !rm.Menu.IsBlocked && urls.Contains(rm.Menu.Url.ToLower()), tracking: false)
                .Select(rm => rm.RoleId);

            return userRepository.GetWhere(u => u.CompanyId == companyId && !u.IsBlocked
                && u.RoleUsers.Any(ru => roleIds.Contains(ru.RoleId)), tracking: false);
        }
    }
}
