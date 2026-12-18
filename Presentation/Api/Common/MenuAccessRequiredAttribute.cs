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
/// denetimiyle birlikte kullanılır. Adresler <see cref="MenuUrls"/>'tedir. Birden çok ekranın kullandığı uçta öteki menüler de
/// verilir (<paramref name="alsoMenuUrls"/>): biri açıksa yeter. AI işinin menüsü ilk adrestir.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class MenuAccessRequiredAttribute : TypeFilterAttribute
{
    public MenuAccessRequiredAttribute(string menuUrl, params string[] alsoMenuUrls) : base(typeof(MenuAccessFilter))
    {
        Arguments = [menuUrl, alsoMenuUrls];
    }

    private sealed class MenuAccessFilter(string menuUrl, string[] alsoMenuUrls, IRoleMenuService roleMenus) : IAsyncAuthorizationFilter
    {
        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (!Guid.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                throw AppErrors.MenuAccessDenied;
            foreach (var url in alsoMenuUrls.Prepend(menuUrl))
            {
                if (await roleMenus.IsUserAuthorizedMenuAsync(userId, url))
                    return;
            }
            throw AppErrors.MenuAccessDenied;
        }
    }
}
