using System.Security.Claims;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Common;

/// <summary>
/// Ucu yalnız aboneliği bu uygulamayı kapsayan şirketlere açar (<see cref="AppErrors.AppNotInPlan"/>, 403). Billing:EnforceAccess
/// kapalıyken hiçbir isteği durdurmaz. Giriş istemeyen uçlar (webhook, site chatbotu) ve arka plan servisleri kapsam dışıdır.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AppAccessRequiredAttribute : TypeFilterAttribute
{
    public AppAccessRequiredAttribute(string appCode) : base(typeof(AppAccessFilter))
    {
        Arguments = [appCode];
    }

    private sealed class AppAccessFilter(string appCode, ISubscriptionOverviewService subscriptions) : IAsyncAuthorizationFilter
    {
        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
                return;

            if (Guid.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                && !await subscriptions.CanUseAppAsync(userId, appCode, context.HttpContext.RequestAborted))
                throw AppErrors.AppNotInPlan;
        }
    }
}
