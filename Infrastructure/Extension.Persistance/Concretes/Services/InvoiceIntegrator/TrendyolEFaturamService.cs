using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.InvoiceIntegrator;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.InvoiceIntegrator;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.InvoiceIntegrator;
/// <summary>
/// Trendyol E-Faturam (bireysel API kullanıcısı) e-arşiv, giden e-fatura ve mükellef sorgulama operasyonları.
/// </summary>
public class TrendyolEFaturamService : ITrendyolEFaturamService
{
    public const string ProviderCode = "trendyolefaturam";

    private const string DefaultBaseUrl = "https://apigateway.trendyolecozum.com";
    private const string DefaultSource = "WEB";
    private const string AccessTokenHeader = "x-access-token";
    private const string CacheKeyPrefix = "trendyolefaturam:session:";
    private static readonly TimeSpan DefaultTokenLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan TokenRefreshMargin = TimeSpan.FromMinutes(1);

    private const string GetTaxPayersToolName = "trendyolefaturam_get_taxpayers";
    private const string CreateEArchiveToolName = "trendyolefaturam_create_earchive";
    private const string CreateEArchiveByFileToolName = "trendyolefaturam_create_earchive_by_file";
    private const string CancelEArchiveToolName = "trendyolefaturam_cancel_earchive";
    private const string GetEArchiveStatusToolName = "trendyolefaturam_get_earchive_status";
    private const string CreateEInvoiceToolName = "trendyolefaturam_create_einvoice";
    private const string CreateEInvoiceByFileToolName = "trendyolefaturam_create_einvoice_by_file";
    private const string GetEInvoiceStatusToolName = "trendyolefaturam_get_einvoice_status";
    private const string GetSentReplyToolName = "trendyolefaturam_get_sent_reply";
    private const string ReSendEInvoiceToolName = "trendyolefaturam_resend_einvoice";

    // API camelCase bekler; gönderilmeyen opsiyonel alanlar null yerine hiç yazılmamalı.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly IExtensionRequestLogContextAccessor _contextAccessor;
    private readonly IMemoryCache _memoryCache;
    private readonly ILogger<TrendyolEFaturamService> _logger;

    public TrendyolEFaturamService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogContextAccessor contextAccessor,
        IMemoryCache memoryCache,
        ILogger<TrendyolEFaturamService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _contextAccessor = contextAccessor;
        _memoryCache = memoryCache;
        _logger = logger;
    }

    /// <summary>
    /// signIn sonucu: token ve istek gövdelerinde zorunlu olan E-Faturam kullanıcı/firma id'leri.
    /// </summary>
    private sealed record Session(string AccessToken, long? UserId, long? CompanyId, DateTimeOffset ExpiresAt);

    /// <summary>
    /// Şirketin çözümlenmiş bağlantı ayarları.
    /// </summary>
    private sealed record Connection(string BaseUrl, string Email, string Password, long? UserId, long? CompanyId, string Source);

    // ══════════════════════════════════════════════════════════════
    // Mükellef sorgulama
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// GET /api/invoice/taxpayers/{taxId}: VKN/TCKN'nin e-fatura etiketlerini döner.
    /// </summary>
    public async Task<List<TrendyolEFaturamTaxPayer>> GetTaxPayersAsync(Guid companyId, TrendyolEFaturamTaxPayerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var taxId = query.TaxId?.Trim();
        if (string.IsNullOrEmpty(taxId) || taxId.Length is < 10 or > 11 || !taxId.All(char.IsDigit))
            throw new InvalidOperationException("taxId 10 haneli VKN veya 11 haneli TCKN olmalıdır.");

        var path = $"/api/invoice/taxpayers/{taxId}";
        if (query.ShowDeleted.HasValue)
            path += $"?showDeleted={(query.ShowDeleted.Value ? "true" : "false")}";

        var content = await SendAsync(companyId, GetTaxPayersToolName, (_, _) => new HttpRequestMessage(HttpMethod.Get, path), cancellationToken);
        return Deserialize<List<TrendyolEFaturamTaxPayer>>(content) ?? [];
    }

    // ══════════════════════════════════════════════════════════════
    // E-Arşiv
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// POST /api/invoice/documents/earchive
    /// </summary>
    public async Task<TrendyolEFaturamInvoiceResponse> CreateEArchiveAsync(Guid companyId, TrendyolEFaturamEArchiveRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateInvoiceRequest(request);

        var content = await SendAsync(
            companyId,
            CreateEArchiveToolName,
            (connection, session) => JsonRequest(HttpMethod.Post, "/api/invoice/documents/earchive", WithIdentity(request, connection, session)),
            cancellationToken);

        return RequireResponse<TrendyolEFaturamInvoiceResponse>(content);
    }

    /// <summary>
    /// POST /api/invoice/documents/earchive-by-file (multipart: invoiceFile + additionalInformation).
    /// </summary>
    public async Task<TrendyolEFaturamInvoiceResponse> CreateEArchiveByFileAsync(Guid companyId, TrendyolEFaturamInvoiceFile file, TrendyolEFaturamFileInfo fileInfo, CancellationToken cancellationToken = default)
    {
        ValidateInvoiceFile(file, fileInfo);

        // E-arşiv dosya bilgisinde targetAlias alanı yoktur.
        var content = await SendAsync(
            companyId,
            CreateEArchiveByFileToolName,
            (connection, session) => FileRequest("/api/invoice/documents/earchive-by-file", file, WithIdentity(fileInfo with { TargetAlias = null }, connection, session)),
            cancellationToken);

        return RequireResponse<TrendyolEFaturamInvoiceResponse>(content);
    }

    /// <summary>
    /// POST /api/invoice/documents/earchive/cancel. Başarıda gövdesiz 200 döner.
    /// </summary>
    public async Task<TrendyolEFaturamOperationResult> CancelEArchiveAsync(Guid companyId, TrendyolEFaturamCancelEArchiveRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var invoiceUuid = RequireInvoiceUuid(request.InvoiceUuid);

        await SendAsync(
            companyId,
            CancelEArchiveToolName,
            (connection, session) => JsonRequest(HttpMethod.Post, "/api/invoice/documents/earchive/cancel", new
            {
                invoiceUuid,
                companyId = RequireCompanyId(request.CompanyId, connection, session)
            }),
            cancellationToken);

        return new TrendyolEFaturamOperationResult(true, invoiceUuid);
    }

    /// <summary>
    /// GET /api/invoice/documents/earchive/status/{invoiceUuid}
    /// </summary>
    public async Task<TrendyolEFaturamInvoiceStatusResponse> GetEArchiveStatusAsync(Guid companyId, Guid invoiceUuid, CancellationToken cancellationToken = default)
    {
        RequireInvoiceUuid(invoiceUuid);

        var content = await SendAsync(
            companyId,
            GetEArchiveStatusToolName,
            (_, _) => new HttpRequestMessage(HttpMethod.Get, $"/api/invoice/documents/earchive/status/{invoiceUuid}"),
            cancellationToken);

        return RequireResponse<TrendyolEFaturamInvoiceStatusResponse>(content);
    }

    // ══════════════════════════════════════════════════════════════
    // Giden e-Fatura
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// POST /api/invoice/documents/outgoing-einvoice
    /// </summary>
    public async Task<TrendyolEFaturamInvoiceResponse> CreateOutgoingEInvoiceAsync(Guid companyId, TrendyolEFaturamEInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateInvoiceRequest(request);

        var content = await SendAsync(
            companyId,
            CreateEInvoiceToolName,
            (connection, session) => JsonRequest(HttpMethod.Post, "/api/invoice/documents/outgoing-einvoice", WithIdentity(request, connection, session)),
            cancellationToken);

        return RequireResponse<TrendyolEFaturamInvoiceResponse>(content);
    }

    /// <summary>
    /// POST /api/invoice/documents/outgoing-einvoice-by-file (multipart: invoiceFile + additionalInformation).
    /// </summary>
    public async Task<TrendyolEFaturamInvoiceResponse> CreateOutgoingEInvoiceByFileAsync(Guid companyId, TrendyolEFaturamInvoiceFile file, TrendyolEFaturamFileInfo fileInfo, CancellationToken cancellationToken = default)
    {
        ValidateInvoiceFile(file, fileInfo);

        var content = await SendAsync(
            companyId,
            CreateEInvoiceByFileToolName,
            (connection, session) => FileRequest("/api/invoice/documents/outgoing-einvoice-by-file", file, WithIdentity(fileInfo, connection, session)),
            cancellationToken);

        return RequireResponse<TrendyolEFaturamInvoiceResponse>(content);
    }

    /// <summary>
    /// GET /api/invoice/documents/outgoing-einvoice/status/{invoiceUuid}
    /// </summary>
    public async Task<TrendyolEFaturamInvoiceStatusResponse> GetOutgoingEInvoiceStatusAsync(Guid companyId, Guid invoiceUuid, CancellationToken cancellationToken = default)
    {
        RequireInvoiceUuid(invoiceUuid);

        var content = await SendAsync(
            companyId,
            GetEInvoiceStatusToolName,
            (_, _) => new HttpRequestMessage(HttpMethod.Get, $"/api/invoice/documents/outgoing-einvoice/status/{invoiceUuid}"),
            cancellationToken);

        return RequireResponse<TrendyolEFaturamInvoiceStatusResponse>(content);
    }

    /// <summary>
    /// GET /api/invoice/documents/sent-reply/{companyId}/{invoiceUuid}. Yoldaki companyId E-Faturam firma id'sidir.
    /// </summary>
    public async Task<TrendyolEFaturamSentReply> GetSentReplyAsync(Guid companyId, Guid invoiceUuid, CancellationToken cancellationToken = default)
    {
        RequireInvoiceUuid(invoiceUuid);

        var content = await SendAsync(
            companyId,
            GetSentReplyToolName,
            (connection, session) => new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/invoice/documents/sent-reply/{RequireCompanyId(null, connection, session)}/{invoiceUuid}"),
            cancellationToken);

        return RequireResponse<TrendyolEFaturamSentReply>(content);
    }

    /// <summary>
    /// POST /api/invoice/documents/outgoing-einvoice/resend. Başarıda gövdesiz 200 döner.
    /// </summary>
    public async Task<TrendyolEFaturamOperationResult> ReSendOutgoingEInvoiceAsync(Guid companyId, TrendyolEFaturamReSendEInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var invoiceUuid = RequireInvoiceUuid(request.InvoiceUuid);

        await SendAsync(
            companyId,
            ReSendEInvoiceToolName,
            (connection, session) => JsonRequest(HttpMethod.Post, "/api/invoice/documents/outgoing-einvoice/resend", new
            {
                invoiceUuid,
                newTargetAlias = string.IsNullOrWhiteSpace(request.NewTargetAlias) ? null : request.NewTargetAlias.Trim(),
                companyId = RequireCompanyId(request.CompanyId, connection, session)
            }),
            cancellationToken);

        return new TrendyolEFaturamOperationResult(true, invoiceUuid);
    }

    // ══════════════════════════════════════════════════════════════
    // HTTP çalıştırma
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// İsteği oturum token'ıyla gönderir; token süresi dolmuşsa (401) bir kez yeniden giriş yapıp tekrar dener.
    /// Router dışından gelen çağrılarda da istek loglarının doğru tool adıyla yazılmasını sağlar.
    /// </summary>
    private async Task<string> SendAsync(
        Guid companyId,
        string toolName,
        Func<Connection, Session, HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        var isLocalContext = _contextAccessor.Current == null;
        if (isLocalContext)
            _contextAccessor.Set(companyId, ProviderCode, toolName);

        try
        {
            var connection = await GetConnectionAsync(companyId, cancellationToken);
            using var client = _httpClientFactory.CreateClient("extension-http-logger");

            for (var attempt = 1; ; attempt++)
            {
                var session = await GetSessionAsync(companyId, connection, forceRefresh: attempt > 1, cancellationToken);

                using var request = requestFactory(connection, session);
                request.RequestUri = new Uri(connection.BaseUrl + request.RequestUri!.OriginalString);
                request.Headers.TryAddWithoutValidation(AccessTokenHeader, session.AccessToken);

                using var response = await client.SendAsync(request, cancellationToken);
                var content = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 1)
                    continue;

                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException($"Trendyol E-Faturam API hata: {(int)response.StatusCode} - {ResolveErrorMessage(content)}");

                return content;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not InvalidOperationException)
        {
            _logger.LogError(ex, "Trendyol E-Faturam isteği başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            throw new InvalidOperationException($"Trendyol E-Faturam isteği başarısız: {ex.Message}", ex);
        }
        finally
        {
            if (isLocalContext)
                _contextAccessor.Clear();
        }
    }

    private async Task<Connection> GetConnectionAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);

        return new Connection(
            (credentials.Get("base_url") ?? DefaultBaseUrl).Trim().TrimEnd('/'),
            credentials.Require("email"),
            credentials.Require("password"),
            ParseLong(credentials.Get("user_id")),
            ParseLong(credentials.Get("company_id")),
            (credentials.Get("source") ?? DefaultSource).Trim().ToUpperInvariant());
    }

    /// <summary>
    /// Token'ı önbellekten döner; yoksa veya zorla yenilenecekse signIn yapar.
    /// </summary>
    private async Task<Session> GetSessionAsync(Guid companyId, Connection connection, bool forceRefresh, CancellationToken cancellationToken)
    {
        var cacheKey = $"{CacheKeyPrefix}{companyId}:{connection.BaseUrl}:{connection.Email}";
        if (!forceRefresh && _memoryCache.TryGetValue(cacheKey, out Session? cached) && cached is not null)
            return cached;

        var session = await SignInAsync(connection, cancellationToken);
        var lifetime = session.ExpiresAt - DateTimeOffset.UtcNow - TokenRefreshMargin;
        if (lifetime > TimeSpan.Zero)
            _memoryCache.Set(cacheKey, session, lifetime);

        return session;
    }

    /// <summary>
    /// POST /api/auth/signin. Token yanıt header'ında (x-access-token) döner.
    /// Şifre ExtensionRequestLogs'a yazılmasın diye loglamasız istemci kullanılır.
    /// </summary>
    private async Task<Session> SignInAsync(Connection connection, CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, connection.BaseUrl + "/api/auth/signin")
        {
            Content = new StringContent(JsonSerializer.Serialize(new { email = connection.Email, password = connection.Password }), Encoding.UTF8, "application/json")
        };

        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Trendyol E-Faturam giriş başarısız: {(int)response.StatusCode} - {ResolveErrorMessage(content)}");

        if (!response.Headers.TryGetValues(AccessTokenHeader, out var tokens) || tokens.FirstOrDefault() is not { Length: > 0 } token)
            throw new InvalidOperationException("Trendyol E-Faturam giriş yanıtında x-access-token bulunamadı.");

        var claims = ReadJwtClaims(token);
        var userId = FindLongClaim(claims, "userid") ?? ParseLong(content.Trim().Trim('"'));
        var companyId = FindLongClaim(claims, "companyid");
        var expiresAt = FindLongClaim(claims, "exp") is { } exp
            ? DateTimeOffset.FromUnixTimeSeconds(exp)
            : DateTimeOffset.UtcNow + DefaultTokenLifetime;

        return new Session(token, userId, companyId, expiresAt);
    }

    private static HttpRequestMessage JsonRequest(HttpMethod method, string path, object body)
        => new(method, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, body.GetType(), JsonOptions), Encoding.UTF8, "application/json")
        };

    private static HttpRequestMessage FileRequest(string path, TrendyolEFaturamInvoiceFile file, TrendyolEFaturamFileInfo fileInfo)
    {
        var fileContent = new ByteArrayContent(file.Content);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/xml");

        var infoContent = new StringContent(JsonSerializer.Serialize(fileInfo, JsonOptions), Encoding.UTF8, "application/json");

        var form = new MultipartFormDataContent
        {
            { fileContent, "invoiceFile", file.FileName },
            { infoContent, "additionalInformation" }
        };

        return new HttpRequestMessage(HttpMethod.Post, path) { Content = form };
    }

    // ══════════════════════════════════════════════════════════════
    // Kimlik alanları (companyId / userId / source)
    // ══════════════════════════════════════════════════════════════

    // Çağıran değer vermediyse sırasıyla ayar (company_id / user_id), token claim'i kullanılır.
    private static TRequest WithIdentity<TRequest>(TRequest request, Connection connection, Session session)
        where TRequest : TrendyolEFaturamInvoiceRequestBase
        => request with
        {
            CompanyId = RequireCompanyId(request.CompanyId, connection, session),
            UserId = RequireUserId(request.UserId, connection, session),
            Source = string.IsNullOrWhiteSpace(request.Source) ? connection.Source : request.Source.Trim().ToUpperInvariant()
        };

    private static TrendyolEFaturamFileInfo WithIdentity(TrendyolEFaturamFileInfo fileInfo, Connection connection, Session session)
        => fileInfo with
        {
            CompanyId = RequireCompanyId(fileInfo.CompanyId, connection, session),
            UserId = RequireUserId(fileInfo.UserId, connection, session),
            Source = string.IsNullOrWhiteSpace(fileInfo.Source) ? connection.Source : fileInfo.Source.Trim().ToUpperInvariant()
        };

    private static long RequireCompanyId(long? requested, Connection connection, Session session)
        => requested is > 0 ? requested.Value
            : connection.CompanyId ?? session.CompanyId
            ?? throw new InvalidOperationException("Trendyol E-Faturam firma id'si token'dan okunamadı; extension ayarlarına 'company_id' girilmelidir.");

    private static long RequireUserId(long? requested, Connection connection, Session session)
        => requested is > 0 ? requested.Value
            : connection.UserId ?? session.UserId
            ?? throw new InvalidOperationException("Trendyol E-Faturam kullanıcı id'si token'dan okunamadı; extension ayarlarına 'user_id' girilmelidir.");

    // ══════════════════════════════════════════════════════════════
    // Doğrulama
    // ══════════════════════════════════════════════════════════════

    // API'nin 422 ile döneceği eksikleri istek atmadan yakalar; tam şema doğrulaması API'ye bırakılır.
    private static void ValidateInvoiceRequest(TrendyolEFaturamInvoiceRequestBase request)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(request.RecipientInfo?.TaxId)) missing.Add("recipientInfo.taxId");
        if (string.IsNullOrWhiteSpace(request.RecipientInfo?.City)) missing.Add("recipientInfo.city");
        if (string.IsNullOrWhiteSpace(request.RecipientInfo?.Name)) missing.Add("recipientInfo.name");
        if (request.InvoiceInfo is null) missing.Add("invoiceInfo");
        if (request.InvoiceLines is not { Count: > 0 }) missing.Add("invoiceLines");
        if (request.TotalTax is null) missing.Add("totalTax");
        if (request.InvoiceTotal is null) missing.Add("invoiceTotal");

        if (missing.Count > 0)
            throw new InvalidOperationException($"Zorunlu alanlar eksik: {string.Join(", ", missing)}.");

        if (request.AutoInvoiceId != true && string.IsNullOrWhiteSpace(request.InvoiceInfo!.InvoiceId))
            throw new InvalidOperationException("autoInvoiceId true değilse invoiceInfo.invoiceId (16 haneli fatura numarası) zorunludur.");
    }

    private static void ValidateInvoiceFile(TrendyolEFaturamInvoiceFile file, TrendyolEFaturamFileInfo fileInfo)
    {
        ArgumentNullException.ThrowIfNull(fileInfo);

        if (file is null || file.Content.Length == 0)
            throw new InvalidOperationException("Fatura XML dosyası zorunludur.");
    }

    private static Guid RequireInvoiceUuid(Guid? invoiceUuid)
        => invoiceUuid is { } value && value != Guid.Empty
            ? value
            : throw new InvalidOperationException("invoiceUuid (fatura ETTN) zorunludur.");

    // ══════════════════════════════════════════════════════════════
    // Yardımcılar
    // ══════════════════════════════════════════════════════════════

    private static T RequireResponse<T>(string content)
        => Deserialize<T>(content) ?? throw new InvalidOperationException("Trendyol E-Faturam yanıtı okunamadı.");

    private static T? Deserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return default;

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    // Hatalar RFC-7807 problem+json döner; detail > title sırasıyla okunur, okunamazsa ham gövde döner.
    private static string ResolveErrorMessage(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return "Yanıt gövdesi boş.";

        try
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                var title = root.TryGetProperty("title", out var t) ? t.ToString() : null;
                var detail = root.TryGetProperty("detail", out var d) ? d.ToString() : null;
                var message = string.Join(" - ", new[] { title, detail }.Where(x => !string.IsNullOrWhiteSpace(x)));
                if (message.Length > 0)
                    return root.TryGetProperty("errors", out var errors) ? $"{message} {errors}" : message;
            }
        }
        catch (JsonException)
        {
        }

        return content;
    }

    private static Dictionary<string, JsonElement> ReadJwtClaims(string token)
    {
        var parts = token.Split('.');
        if (parts.Length < 2)
            return [];

        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');

            using var document = JsonDocument.Parse(Convert.FromBase64String(payload));
            return document.RootElement.EnumerateObject()
                .GroupBy(x => x.Name.Replace("_", string.Empty).ToLowerInvariant())
                .ToDictionary(g => g.Key, g => g.First().Value.Clone());
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return [];
        }
    }

    private static long? FindLongClaim(Dictionary<string, JsonElement> claims, string normalizedName)
    {
        if (!claims.TryGetValue(normalizedName, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out var number) => number,
            JsonValueKind.String => ParseLong(value.GetString()),
            _ => null
        };
    }

    private static long? ParseLong(string? value)
        => long.TryParse(value?.Trim(), out var parsed) && parsed > 0 ? parsed : null;
}
