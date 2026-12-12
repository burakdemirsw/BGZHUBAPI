using System;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;
using Domain.Exceptions;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;
/// <summary>
/// Nebim Integrator istemcisi. Her post öncesi yeni session açar.
/// </summary>
public sealed class NebimIntegratorService : INebimIntegratorService
{
    private const string ProviderCode = "nebim";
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

    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IExtensionRequestLogContextAccessor _logContextAccessor;

    public NebimIntegratorService(
        IMarketplaceCredentialProvider credentialProvider,
        IHttpClientFactory httpClientFactory,
        IExtensionRequestLogContextAccessor logContextAccessor)
    {
        _credentialProvider = credentialProvider;
        _httpClientFactory = httpClientFactory;
        _logContextAccessor = logContextAccessor;
    }

    /// <inheritdoc />
    public async Task<string> ConnectAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        return await ConnectAsync(companyId, credentials);
    }

    /// <inheritdoc />
    public Task<string> PostAsync(Guid companyId, string content, string operationName, CancellationToken cancellationToken = default)
    {
        return SendCommandAsync(companyId, PostCommand, HttpMethod.Post, content, operationName, ExtensionToolTypes.Write);
    }

    /// <inheritdoc />
    public Task<string> RunProcAsync(Guid companyId, NebimRunProcRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ProcName))
            throw AppErrors.NebimProcNameRequired;

        var content = JsonSerializer.Serialize(request, RequestJsonOptions);
        return SendCommandAsync(companyId, RunProcCommand, HttpMethod.Get, content, $"RunProc:{request.ProcName}", ExtensionToolTypes.Read);
    }

    private async Task<string> SendCommandAsync(
        Guid companyId,
        string command,
        HttpMethod method,
        string content,
        string operationName,
        string toolType)
    {
        var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode);
        var sessionId = await ConnectAsync(companyId, credentials);

        _logContextAccessor.Set(companyId, ProviderCode, operationName, toolType);

        using var client = _httpClientFactory.CreateClient("extension-http-logger");
        client.Timeout = PostTimeout;

        var url = $"{GetBaseUrl(credentials)}/(S({sessionId}))/IntegratorService/{command}"+"?";
        using var body = new StringContent(content, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(url, body);
        var result = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw AppErrors.NebimIntegratorError($"{operationName}: HTTP {(int)response.StatusCode} - {result}");

        // Nebim hataları HTTP 200 ile, gövdede StatusCode=400 olarak döner.
        var errorMessage = TryGetErrorMessage(result);
        if (errorMessage is not null)
            throw AppErrors.NebimIntegratorError($"{operationName}: {errorMessage}");

        return result;
    }

    private async Task<string> ConnectAsync(Guid companyId, MarketplaceCredentials credentials)
    {
        var query = JsonSerializer.Serialize(new
        {
            ModelType = 1,
            DatabaseName = credentials.Require(DatabaseNameKey),
            UserGroupCode = credentials.Require(UserGroupCodeKey),
            UserName = credentials.Require(UserNameKey),
            Password = credentials.Require(PasswordKey)
        });

        _logContextAccessor.Set(companyId, ProviderCode, ConnectOperationName, ExtensionToolTypes.Read);

        using var client = _httpClientFactory.CreateClient("extension-http-logger");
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

    private static string GetBaseUrl(MarketplaceCredentials credentials)
    {
        var url = credentials.Require(IntegratorUrlKey).TrimEnd('/');
        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? url
            : $"http://{url}";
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
