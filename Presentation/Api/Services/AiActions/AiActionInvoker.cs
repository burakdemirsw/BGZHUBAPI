using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;

namespace Api.Services.AiActions;

/// <param name="StatusCode">Ucun yanıt kodu.</param>
/// <param name="Body">Yanıt gövdesi (JSON); boş olabilir.</param>
internal sealed record AiActionResponse(int StatusCode, string Body);

/// <summary>
/// Ucu ağa çıkmadan, soran kullanıcı adına çalıştırır: MVC'nin çağırıcısı kullanılır, böylece ucun yetki filtreleri
/// (uygulama lisansı, menü, Sistem Yöneticisi), model doğrulaması ve yanıtı ekrandan gelen istekteki gibi çalışır. Her çağrı
/// kendi kapsamındadır (DbContext sohbetinkiyle paylaşılmaz). Hata fırlatan uç fırlatır; çağıran yakalar.
/// </summary>
internal sealed class AiActionInvoker(
    IServiceScopeFactory scopeFactory,
    IActionInvokerFactory invokerFactory,
    IHttpContextAccessor httpContextAccessor)
{
    /// <summary>Ekrandan gelen isteğin kimlik şeması; uçların <c>[Authorize]</c>'ı bunu bekler.</summary>
    private const string AuthenticationType = "Admin";

    public async Task<AiActionResponse> InvokeAsync(
        ControllerActionDescriptor descriptor, Guid userId, string? bodyJson, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        await using var responseBody = new MemoryStream();
        var httpContext = CreateHttpContext(descriptor, userId, bodyJson, scope.ServiceProvider, responseBody, cancellationToken);

        var routeData = new RouteData();
        foreach (var (key, value) in descriptor.RouteValues)
            routeData.Values[key] = value;

        var invoker = invokerFactory.CreateInvoker(new ActionContext(httpContext, routeData, descriptor))
            ?? throw new InvalidOperationException($"Uç çalıştırılamadı: {descriptor.DisplayName}");

        // Kullanıcıyı HttpContext'ten okuyan servisler de aynı isteği görsün
        var previous = httpContextAccessor.HttpContext;
        httpContextAccessor.HttpContext = httpContext;
        try
        {
            await invoker.InvokeAsync();
        }
        finally
        {
            httpContextAccessor.HttpContext = previous;
        }

        return new AiActionResponse(httpContext.Response.StatusCode, Encoding.UTF8.GetString(responseBody.ToArray()));
    }

    private static DefaultHttpContext CreateHttpContext(
        ControllerActionDescriptor descriptor,
        Guid userId,
        string? bodyJson,
        IServiceProvider services,
        Stream responseBody,
        CancellationToken cancellationToken)
    {
        var httpContext = new DefaultHttpContext
        {
            RequestServices = services,
            RequestAborted = cancellationToken,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], AuthenticationType))
        };

        var request = httpContext.Request;
        request.Method = FindHttpMethod(descriptor);
        request.Scheme = Uri.UriSchemeHttps;
        request.Host = new HostString("localhost");
        request.Path = "/" + descriptor.AttributeRouteInfo!.Template!.TrimStart('/');
        if (bodyJson is not null)
        {
            var bytes = Encoding.UTF8.GetBytes(bodyJson);
            request.Body = new MemoryStream(bytes);
            request.ContentType = "application/json; charset=utf-8";
            request.ContentLength = bytes.Length;
        }

        httpContext.Response.Body = responseBody;
        return httpContext;
    }

    private static string FindHttpMethod(ControllerActionDescriptor descriptor)
        => descriptor.ActionConstraints?.OfType<HttpMethodActionConstraint>().SelectMany(constraint => constraint.HttpMethods).FirstOrDefault()
            ?? descriptor.EndpointMetadata.OfType<IHttpMethodMetadata>().SelectMany(metadata => metadata.HttpMethods).FirstOrDefault()
            ?? HttpMethods.Post;
}
