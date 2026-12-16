using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Api.Services.AiActions;

/// <param name="StatusCode">Ucun yanıt kodu.</param>
/// <param name="Body">Yanıt gövdesi (JSON); boş olabilir.</param>
internal sealed record AiActionResponse(int StatusCode, string Body);

/// <summary>Uca gidecek istek.</summary>
/// <param name="BodyJson">Gövde (JSON); gövde almayan uçta null.</param>
/// <param name="RouteValues">Rotadaki parametrelerin değerleri (ör. <c>id</c>).</param>
/// <param name="Query">Sorgu alanları; liste alanı tekrarlanır.</param>
internal sealed record AiActionCall(
    string? BodyJson,
    IReadOnlyDictionary<string, string> RouteValues,
    IReadOnlyList<KeyValuePair<string, string>> Query);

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
        ControllerActionDescriptor descriptor, RoutePattern route, Guid userId, AiActionCall call, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        await using var responseBody = new MemoryStream();
        var httpContext = CreateHttpContext(descriptor, route, userId, call, scope.ServiceProvider, responseBody, cancellationToken);

        var routeData = new RouteData();
        foreach (var (key, value) in descriptor.RouteValues)
            routeData.Values[key] = value;
        foreach (var (key, value) in call.RouteValues)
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
        RoutePattern route,
        Guid userId,
        AiActionCall call,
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
        request.Path = BuildPath(route, call.RouteValues);
        if (call.Query.Count > 0)
        {
            var query = new QueryBuilder();
            foreach (var (key, value) in call.Query)
                query.Add(key, value);
            request.QueryString = query.ToQueryString();
        }

        if (call.BodyJson is not null)
        {
            var bytes = Encoding.UTF8.GetBytes(call.BodyJson);
            request.Body = new MemoryStream(bytes);
            request.ContentType = "application/json; charset=utf-8";
            request.ContentLength = bytes.Length;
        }

        httpContext.Response.Body = responseBody;
        return httpContext;
    }

    /// <summary>Rotadaki parametrelerin yerine değerleri yazılır; değeri olmayan isteğe bağlı parametre atlanır.</summary>
    private static string BuildPath(RoutePattern route, IReadOnlyDictionary<string, string> values)
    {
        var segments = new List<string>();
        foreach (var segment in route.PathSegments)
        {
            var text = new StringBuilder();
            foreach (var part in segment.Parts)
            {
                switch (part)
                {
                    case RoutePatternLiteralPart literal:
                        text.Append(literal.Content);
                        break;
                    case RoutePatternSeparatorPart separator:
                        text.Append(separator.Content);
                        break;
                    case RoutePatternParameterPart parameter when values.TryGetValue(parameter.Name, out var value):
                        text.Append(Uri.EscapeDataString(value));
                        break;
                }
            }

            if (text.Length > 0)
                segments.Add(text.ToString());
        }

        return "/" + string.Join('/', segments);
    }

    private static string FindHttpMethod(ControllerActionDescriptor descriptor)
        => descriptor.ActionConstraints?.OfType<HttpMethodActionConstraint>().SelectMany(constraint => constraint.HttpMethods).FirstOrDefault()
            ?? descriptor.EndpointMetadata.OfType<IHttpMethodMetadata>().SelectMany(metadata => metadata.HttpMethods).FirstOrDefault()
            ?? HttpMethods.Post;
}
