using System.Security.Claims;
using Application.DTOs.RoleUser;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Common;

/// <summary>
/// Ucu yalnız <see cref="RoleNames.SystemAdmin"/> rolündeki kullanıcıya açar; diğer oturumlu kullanıcılar 403
/// (<see cref="AppErrors.SystemAdminRequired"/>) alır. Sınıfın <c>[Authorize]</c>'ı ile birlikte kullanılır.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SystemAdminRequiredAttribute : TypeFilterAttribute
{
    public SystemAdminRequiredAttribute() : base(typeof(SystemAdminFilter))
    {
    }

    private sealed class SystemAdminFilter : IAsyncAuthorizationFilter
    {
        private readonly IRoleUserService _roleUserService;

        public SystemAdminFilter(IRoleUserService roleUserService)
        {
            _roleUserService = roleUserService;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            bool isAdmin = Guid.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                && await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, context.HttpContext.RequestAborted);
            if (!isAdmin)
                throw AppErrors.SystemAdminRequired;
        }
    }
}
