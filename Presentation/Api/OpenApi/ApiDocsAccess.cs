using System.Security.Claims;
using Application.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Api.OpenApi;

/// <summary>
/// API belgesinin (Scalar ve OpenAPI şeması) erişimi: geliştirme ortamı dışında yalnız Sistem Yöneticisi, e-posta / şifre ve
/// e-postaya gelen kodla girer (<c>ApiDocsLoginController</c>). Belge tarayıcıda gezilerek açıldığı için oturum JWT ile
/// değil, yalnız belgede geçen ayrı bir çerezle taşınır; çerez API uçlarında yetki vermez.
/// </summary>
public static class ApiDocsAccess
{
    public const string Scheme = "ApiDocs";
    public const string LoginPagePath = "/api-docs/login.html";
    public const string RateLimitPolicyName = "ApiDocsLogin";

    // Önek, çerezin yalnız HTTPS'te ve yalnız bu alan adında geçmesini tarayıcıya zorlatır
    private const string CookieName = "__Host-BgzHubApiDocs";
    private const string OpenApiPath = "/openapi";

    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(2);

    /// <summary>Belge oturumunun çerez şemasını ekler.</summary>
    public static AuthenticationBuilder AddApiDocsCookie(this AuthenticationBuilder builder) =>
        builder.AddCookie(Scheme, options =>
        {
            options.Cookie.Name = CookieName;
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = SessionLifetime;
            options.SlidingExpiration = false;
            options.Events = new CookieAuthenticationEvents
            {
                OnRedirectToLogin = RedirectToLogin,
                OnValidatePrincipal = RejectIfNoLongerAdminAsync
            };
        });

    /// <summary>Belge uçlarını geliştirme ortamı dışında belge oturumuna bağlar.</summary>
    public static void RequireApiDocsLogin(this IEndpointConventionBuilder endpoints, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
            return;

        endpoints.RequireAuthorization(new AuthorizationPolicyBuilder(Scheme).RequireAuthenticatedUser().Build());
    }

    private static Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        // Şemayı program okur: giriş sayfasının HTML'i yerine 401 alır
        if (context.Request.Path.StartsWithSegments(OpenApiPath))
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else
            context.Response.Redirect(context.Request.PathBase + LoginPagePath);

        return Task.CompletedTask;
    }

    /// <summary>Rolü alınan ya da engellenen kullanıcının açık oturumu süresi beklenmeden düşer.</summary>
    private static async Task RejectIfNoLongerAdminAsync(CookieValidatePrincipalContext context)
    {
        var authService = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
        if (Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            && await authService.IsActiveSystemAdminAsync(userId, context.HttpContext.RequestAborted))
            return;

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(Scheme);
    }
}
