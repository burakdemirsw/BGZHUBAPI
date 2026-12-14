using System;
using System.Collections.Generic;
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
    /// <inheritdoc />
    public class RoleAssignmentAccessService : IRoleAssignmentAccessService
    {
        private readonly IRoleUserRepository _roleUserRepository;
        private readonly IRoleRepository _roleRepository;
        private readonly IRoleUserService _roleUserService;
        private readonly ICompanyAccessService _companyAccessService;

        public RoleAssignmentAccessService(
            IRoleUserRepository roleUserRepository,
            IRoleRepository roleRepository,
            IRoleUserService roleUserService,
            ICompanyAccessService companyAccessService)
        {
            _roleUserRepository = roleUserRepository;
            _roleRepository = roleRepository;
            _roleUserService = roleUserService;
            _companyAccessService = companyAccessService;
        }

        /// <inheritdoc />
        public async Task EnsureCanAssignAsync(Guid userId, IReadOnlyCollection<CreateRoleUserRequest> assignments, CancellationToken cancellationToken = default)
        {
            if (await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken))
                return;

            await EnsureCompanyAdminCanAssignAsync(userId, assignments, cancellationToken);
        }

        /// <inheritdoc />
        public async Task EnsureCanChangeAsync(Guid userId, Guid roleUserId, CancellationToken cancellationToken = default)
        {
            if (await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken))
                return;

            var current = await _roleUserRepository
                .GetWhere(ru => ru.Id == roleUserId, tracking: false)
                .Select(ru => new CreateRoleUserRequest(ru.RoleId, ru.UserId))
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.RoleUserNotFound;

            await EnsureCompanyAdminCanAssignAsync(userId, [current], cancellationToken);
        }

        private async Task EnsureCompanyAdminCanAssignAsync(Guid userId, IReadOnlyCollection<CreateRoleUserRequest> assignments, CancellationToken cancellationToken)
        {
            if (!await _roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken))
                throw AppErrors.RoleAssignmentDenied;

            // Ad, yetkiyi soran IsInRoleAsync gibi veritabanında karşılaştırılır (harf duyarlılığı aynı kalsın)
            var roleIds = assignments.Select(a => a.RoleId).Distinct().ToList();
            if (await _roleRepository
                    .GetWhere(r => roleIds.Contains(r.Id) && r.RoleDescription == RoleNames.SystemAdmin, tracking: false)
                    .AnyAsync(cancellationToken))
                throw AppErrors.SystemAdminRoleProtected;

            foreach (var targetUserId in assignments.Select(a => a.UserId).Distinct())
                await _companyAccessService.EnsureCanAccessUserAsync(userId, targetUserId, cancellationToken);
        }
    }
}
