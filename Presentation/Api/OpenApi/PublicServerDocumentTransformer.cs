using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Api.OpenApi;

/// <summary>
/// OpenAPI dokümanındaki sunucu adresini dışarıdan erişilebilir adrese sabitler.
/// Reverse proxy arkasında ASP.NET kendini Kestrel'in iç adresi (ör. http://192.168.2.39:9090)
/// sanır; Scalar bu adresi kullandığında HTTPS sayfadan HTTP isteği çıkar ve tarayıcı
/// mixed-content olarak engeller — istek sunucuya hiç ulaşmaz.
/// </summary>
internal sealed class PublicServerDocumentTransformer(IOptions<OpenApiServerSettings> settings)
    : IOpenApiDocumentTransformer
{
    private readonly OpenApiServerSettings _settings = settings.Value;

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        var baseUrls = _settings.BaseUrls
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Select(url => url.TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (baseUrls.Count == 0)
            return Task.CompletedTask;

        document.Servers = baseUrls
            .Select(url => new OpenApiServer { Url = url })
            .ToList();

        return Task.CompletedTask;
    }
}
