using Application.DTOs.Common;
using Application.Services;
using Microsoft.Extensions.Options;

namespace Api.Services;

/// <summary>
/// Frontend adresini isteğin <c>Origin</c> başlığından çözer: bağlantıyı oluşturan personel hangi panelden
/// çalışıyorsa müşteriye giden adres de o paneldir. Başlık istemciden geldiği için yalnızca CORS listesindeki
/// (<c>Cors:AllowedOrigins</c>) adresler kabul edilir; API'nin kendi adresi (Scalar vb.) frontend sayılmaz.
/// Başlık yoksa ya da kabul edilmezse <see cref="ClientAppSettings"/> kullanılır.
/// </summary>
public sealed class ClientAppUrlResolver : IClientAppUrlResolver
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ClientAppSettings _clientAppSettings;
    private readonly HashSet<string> _allowedOrigins;

    public ClientAppUrlResolver(
        IHttpContextAccessor httpContextAccessor,
        IOptions<ClientAppSettings> clientAppSettings,
        IConfiguration configuration)
    {
        _httpContextAccessor = httpContextAccessor;
        _clientAppSettings = clientAppSettings.Value;
        _allowedOrigins = new HashSet<string>(
            (configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? []).Select(NormalizeOrigin),
            StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public string BuildUrl(string path)
    {
        var origin = ResolveRequestOrigin();
        return origin is null
            ? _clientAppSettings.BuildUrl(path)
            : $"{origin}/{path.TrimStart('/')}";
    }

    private string? ResolveRequestOrigin()
    {
        var request = _httpContextAccessor.HttpContext?.Request;
        var origin = request?.Headers.Origin.ToString();
        if (request is null || string.IsNullOrWhiteSpace(origin))
            return null;

        origin = NormalizeOrigin(origin);
        if (!_allowedOrigins.Contains(origin))
            return null;

        if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri)
            || string.Equals(originUri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase))
            return null;

        return origin;
    }

    private static string NormalizeOrigin(string origin) => origin.Trim().TrimEnd('/');
}
