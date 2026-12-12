using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Kullanıcının bir şirketin verisine erişip erişemeyeceğini token'daki kullanıcıya göre doğrular: kendi şirketi ya da
    /// Sistem Yöneticisi.
    /// </summary>
    public class CompanyAccessService : ICompanyAccessService
    {
        private readonly IUserRepository _userRepository;
        private readonly IRoleUserService _roleUserService;

        public CompanyAccessService(IUserRepository userRepository, IRoleUserService roleUserService)
        {
            _userRepository = userRepository;
            _roleUserService = roleUserService;
        }

        /// <inheritdoc />
        public async Task EnsureCanAccessCompanyAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
        {
            var userCompanyId = await _userRepository
                .GetWhere(u => u.Id == userId, tracking: false)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);

            if (userCompanyId == companyId)
                return;

            // Sistem Yöneticisi şirket ekranlarında başka şirketlerin kaydını da yönetir
            if (await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken))
                return;

            throw AppErrors.CompanyAccessDenied;
        }

        /// <inheritdoc />
        public async Task EnsureCanAccessUserAsync(Guid userId, Guid targetUserId, CancellationToken cancellationToken = default)
        {
            var target = await _userRepository
                .GetWhere(u => u.Id == targetUserId, tracking: false)
                .Select(u => new { u.CompanyId })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.UserNotFound;

            if (target.CompanyId is { } companyId && companyId != Guid.Empty)
            {
                await EnsureCanAccessCompanyAsync(userId, companyId, cancellationToken);
                return;
            }

            if (!await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken))
                throw AppErrors.CompanyAccessDenied;
        }

        /// <inheritdoc />
        public async Task<Guid?> ResolveCompanyScopeAsync(Guid userId, Guid? requestedCompanyId, CancellationToken cancellationToken = default)
        {
            if (await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken))
                return requestedCompanyId;

            var userCompanyId = await _userRepository
                .GetWhere(u => u.Id == userId, tracking: false)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);

            // Şirketi olmayan kullanıcı hiçbir şirketin verisini görmez
            if (userCompanyId is not { } companyId || companyId == Guid.Empty)
                throw AppErrors.CompanyAccessDenied;

            if (requestedCompanyId.HasValue && requestedCompanyId.Value != companyId)
                throw AppErrors.CompanyAccessDenied;

            return companyId;
        }
    }
}
