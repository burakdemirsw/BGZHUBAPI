using System.Security.Claims;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Common;

/// <summary>
/// Ucu yalnız rollerinden birinde bu ekranın menüsü açık olan kullanıcıya açar; diğer oturumlu kullanıcılar 403
/// (<see cref="AppErrors.MenuAccessDenied"/>) alır. Client'ın sayfa girişinde sorduğu kuralın aynısıdır
/// (<see cref="IRoleMenuService.IsUserAuthorizedMenuAsync"/>). Şirketi doğrulamaz: sınıfın <c>[Authorize]</c>'ı ve şirket
/// denetimiyle birlikte kullanılır. Adresler <see cref="MenuUrls"/>'tedir.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class MenuAccessRequiredAttribute : TypeFilterAttribute
{
    public MenuAccessRequiredAttribute(string menuUrl) : base(typeof(MenuAccessFilter))
    {
        Arguments = [menuUrl];
    }

    private sealed class MenuAccessFilter(string menuUrl, IRoleMenuService roleMenus) : IAsyncAuthorizationFilter
    {
        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            bool hasMenu = Guid.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                && await roleMenus.IsUserAuthorizedMenuAsync(userId, menuUrl);
            if (!hasMenu)
                throw AppErrors.MenuAccessDenied;
        }
    }
}
