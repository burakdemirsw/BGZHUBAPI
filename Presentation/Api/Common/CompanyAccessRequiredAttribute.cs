using System.Security.Claims;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Wms.Application.Services;

namespace Api.Common;

/// <summary>
/// İstekteki <c>CompanyId</c>'yi (gövde modelinin alanı ya da <c>companyId</c> parametresi) token'daki kullanıcıya göre
/// doğrular: başka şirketin kimliğiyle gelen istek 403 (<see cref="AppErrors.CompanyAccessDenied"/>) alır, Sistem Yöneticisi
/// her şirkette işlem yapar (<see cref="ICompanyAccessService"/>). Sınıfın <c>[Authorize]</c>'ı ile birlikte kullanılır.
/// Denetimden geçen tek şirket isteğin WMS veritabanını da belirler (<see cref="IWmsTenantScope"/>).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class CompanyAccessRequiredAttribute : TypeFilterAttribute
{
    public CompanyAccessRequiredAttribute() : base(typeof(CompanyAccessFilter))
    {
    }

    private sealed class CompanyAccessFilter(ICompanyAccessService companyAccess, IWmsTenantScope tenantScope) : IAsyncActionFilter
    {
        private const string CompanyIdName = "CompanyId";

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (!Guid.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                throw AppErrors.CompanyAccessDenied;

            var companyIds = context.ActionArguments
                .Select(argument => FindCompanyId(argument.Key, argument.Value))
                .OfType<Guid>()
                .Distinct()
                .ToList();

            // Şirket taşımayan bir uç eklenirse denetimsiz kalmasın
            if (companyIds.Count == 0)
                throw AppErrors.CompanyAccessDenied;

            foreach (var companyId in companyIds)
                await companyAccess.EnsureCanAccessCompanyAsync(userId, companyId, context.HttpContext.RequestAborted);

            // Sistem Yöneticisi başka şirket adına istediyse o şirketin veritabanı açılır
            if (companyIds.Count == 1)
                tenantScope.Use(companyIds[0]);

            await next();
        }

        private static Guid? FindCompanyId(string name, object? value) => value switch
        {
            null => null,
            Guid id => string.Equals(name, CompanyIdName, StringComparison.OrdinalIgnoreCase) ? id : null,
            _ => value.GetType().GetProperty(CompanyIdName)?.GetValue(value) as Guid?
        };
    }
}
