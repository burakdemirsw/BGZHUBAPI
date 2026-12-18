using System;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Connection;

/// <summary>
/// Nebim Integrator yolu (IntegratorService/Connect, RunProc, post). Oturum verilmeyen her istekten önce yeni oturum açar.
/// </summary>
public sealed class NebimIntegratorChannel(
    IHttpClientFactory httpClientFactory,
    IExtensionRequestLogContextAccessor logContextAccessor) : INebimConnectionChannel
{
    private const string UserNameKey = "userName";
    private const string UserGroupCodeKey = "userGroupCode";
    private const string PasswordKey = "password";
    private const string IntegratorUrlKey = "nebim_integrator_url";
    private const string DatabaseNameKey = "databaseName";
    private const string PostCommand = "post";
    private const string RunProcCommand = "RunProc";
    private const string ConnectOperationName = "Connect";

    private static readonly TimeSpan PostTimeout = TimeSpan.FromMinutes(5);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    // Türkçe karakterler \uXXXX'e çevrilmeden, olduğu gibi gönderilir.
    private static readonly JsonSerializerOptions RequestJsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc />
    public string Method => NebimConnectionMethods.Integrator;

    /// <inheritdoc />
    public async Task<string> OpenSessionAsync(Guid companyId, MarketplaceCredentials credentials, CancellationToken cancellationToken)
    {
        var query = JsonSerializer.Serialize(new
        {
            ModelType = 1,
            DatabaseName = credentials.Require(DatabaseNameKey),
            UserGroupCode = credentials.Require(UserGroupCodeKey),
            UserName = credentials.Require(UserNameKey),
            Password = credentials.Require(PasswordKey)
        });

        logContextAccessor.Set(companyId, credentials.Provider, ConnectOperationName, ExtensionToolTypes.Read);

        using var client = httpClientFactory.CreateClient("extension-http-logger");
        var url = $"{GetBaseUrl(credentials)}/IntegratorService/Connect?{Uri.EscapeDataString(query)}";

        using var response = await client.GetAsync(url);
        if (!response.IsSuccessStatusCode)
            throw AppErrors.NebimIntegratorConnectionFailed;

        var responseBody = await response.Content.ReadAsStringAsync();
        var session = JsonSerializer.Deserialize<NebimSessionResponse>(responseBody, JsonOptions);
        if (session is null || session.StatusCode != 200 || string.IsNullOrWhiteSpace(session.SessionId))
            throw AppErrors.NebimIntegratorConnectionFailed;

        return session.SessionId;
    }

    /// <inheritdoc />
    public Task<string> RunProcAsync(Guid companyId, MarketplaceCredentials credentials, NebimRunProcRequest request, string? sessionId, CancellationToken cancellationToken)
    {
        var content = JsonSerializer.Serialize(request, RequestJsonOptions);
        return SendCommandAsync(companyId, credentials, RunProcCommand, content, $"RunProc:{request.ProcName}", ExtensionToolTypes.Read, sessionId, cancellationToken);
    }

    /// <inheritdoc />
    public Task<string> PostAsync(Guid companyId, MarketplaceCredentials credentials, string content, string operationName, CancellationToken cancellationToken)
        => SendCommandAsync(companyId, credentials, PostCommand, content, operationName, ExtensionToolTypes.Write, sessionId: null, cancellationToken);

    /// <summary>Nebim, RunProc ile nesne oluşturulmasına izin vermez: ilk adımı Nebim sorumlusu çalıştırır.</summary>
    public Task<NebimInstallerCreation> TryCreateInstallerAsync(Guid companyId, MarketplaceCredentials credentials, string installerScript, CancellationToken cancellationToken)
        => Task.FromResult(NebimInstallerCreation.NotSupported);

    private async Task<string> SendCommandAsync(
        Guid companyId,
        MarketplaceCredentials credentials,
        string command,
        string content,
        string operationName,
        string toolType,
        string? sessionId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            sessionId = await OpenSessionAsync(companyId, credentials, cancellationToken);

        logContextAccessor.Set(companyId, credentials.Provider, operationName, toolType);

        using var client = httpClientFactory.CreateClient("extension-http-logger");
        client.Timeout = PostTimeout;

        var url = $"{GetBaseUrl(credentials)}/(S({sessionId}))/IntegratorService/{command}"+"?";
        using var body = new StringContent(content, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(url, body, cancellationToken);
        var result = await response.Content.ReadAsStringAsync(cancellationToken);

        // Gövdenin geri kalanı Nebim sunucusunun base64 yığın dökümüdür (StackTrace): hata araç sonucu olarak modele gidiyor ve
        // sorunun sonraki her isteğinde yeniden okunuyordu. Hata numarası ve prosedür adı da açıklamadadır.
        if (!response.IsSuccessStatusCode)
            throw AppErrors.NebimIntegratorError($"{operationName}: HTTP {(int)response.StatusCode} - {ReadExceptionMessage(result) ?? Shorten(result)}");

        // Nebim hataları HTTP 200 ile, gövdede StatusCode=400 olarak döner.
        var errorMessage = TryGetErrorMessage(result);
        if (errorMessage is not null)
            throw AppErrors.NebimIntegratorError($"{operationName}: {errorMessage}");

        return result;
    }

    private static string GetBaseUrl(MarketplaceCredentials credentials)
    {
        var url = credentials.Require(IntegratorUrlKey).TrimEnd('/');
        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? url
            : $"http://{url}";
    }

    /// <summary>JSON olmayan hata gövdesinin (HTML hata sayfası, yığın dökümü) başı.</summary>
    private static string Shorten(string result)
    {
        const int maxLength = 300;
        var text = string.Join(' ', result.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length > maxLength ? text[..maxLength] + "…" : text;
    }

    /// <summary>Hata gövdesindeki açıklama (<c>ExceptionMessage</c>); gövde JSON değilse ya da açıklama boşsa null.</summary>
    private static string? ReadExceptionMessage(string result)
    {
        try
        {
            using var document = JsonDocument.Parse(result);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("ExceptionMessage", out var message)
                && message.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(message.GetString())
                ? message.GetString()!.Trim()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? TryGetErrorMessage(string result)
    {
        try
        {
            using var document = JsonDocument.Parse(result);
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
                return null;

            var exceptionMessage = root.TryGetProperty("ExceptionMessage", out var message) && message.ValueKind == JsonValueKind.String
                ? message.GetString()
                : null;

            var hasErrorStatus = root.TryGetProperty("StatusCode", out var statusCode)
                && statusCode.ValueKind == JsonValueKind.Number
                && statusCode.GetInt32() >= 400;

            // Nebim bazı hatalarda StatusCode göndermez, sadece ExceptionMessage döner.
            if (!hasErrorStatus && string.IsNullOrWhiteSpace(exceptionMessage))
                return null;

            return string.IsNullOrWhiteSpace(exceptionMessage) ? "Nebim Integrator hatası." : exceptionMessage.Trim();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record NebimSessionResponse(
        [property: JsonPropertyName("ModelType")] int ModelType,
        [property: JsonPropertyName("Status")] string? Status,
        [property: JsonPropertyName("StatusCode")] int StatusCode,
        [property: JsonPropertyName("SessionID")] string? SessionId);
}
