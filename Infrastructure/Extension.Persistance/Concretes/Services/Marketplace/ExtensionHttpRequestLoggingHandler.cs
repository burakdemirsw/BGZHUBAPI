using System;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Extension.Application.Services.Marketplace;
using Ai.Domain.Entities;
using Extension.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Marketplace;
/// <summary>
/// Extension kapsamındaki dış HTTP yazma çağrılarını veritabanına loglar; okumalar (listeleme, sorgulama) yazılmaz.
/// </summary>
public class ExtensionHttpRequestLoggingHandler : DelegatingHandler
{
    private const int MaxContentLength = 10000;

    private static readonly Regex SoapSecretPattern = new(
        "(?<open><(?:[A-Za-z0-9_]+:)?appSecret>)[^<]*(?<close></(?:[A-Za-z0-9_]+:)?appSecret>)",
        RegexOptions.Compiled);

    private readonly IExtensionRequestLogContextAccessor _contextAccessor;
    private readonly IExtensionRequestLogRepository _extensionRequestLogRepository;
    private readonly ILogger<ExtensionHttpRequestLoggingHandler> _logger;

    public ExtensionHttpRequestLoggingHandler(
        IExtensionRequestLogContextAccessor contextAccessor,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        ILogger<ExtensionHttpRequestLoggingHandler> logger)
    {
        _contextAccessor = contextAccessor;
        _extensionRequestLogRepository = extensionRequestLogRepository;
        _logger = logger;
    }

    /// <summary>
    /// HTTP isteğini işler; context bir yazma işlemine aitse ExtensionRequestLogs tablosuna yazar.
    /// </summary>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var context = _contextAccessor.Current;
        // Yazma işlemi içindeki GET'ler de okumadır (oturum açma, kaydı bulma).
        if (context is null || context.ToolType != ExtensionToolTypes.Write || request.Method == HttpMethod.Get)
            return await base.SendAsync(request, cancellationToken);

        var startedAt = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        var requestBody = await ReadRequestBodyAsync(request, cancellationToken);

        HttpResponseMessage? response = null;
        string? responseBody = null;
        string? errorMessage = null;
        bool isSuccess = false;

        try
        {
            response = await base.SendAsync(request, cancellationToken);
            responseBody = await ReadResponseBodyAsync(response, cancellationToken);
            isSuccess = response.IsSuccessStatusCode;
            return response;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            throw;
        }
        finally
        {
            stopwatch.Stop();
            try
            {
                var now = DateTime.UtcNow;
                var payload = JsonSerializer.Serialize(new
                {
                    method = request.Method.Method,
                    url = request.RequestUri?.ToString(),
                    body = requestBody
                });

                var responsePayload = JsonSerializer.Serialize(new
                {
                    statusCode = (int?)response?.StatusCode,
                    body = responseBody
                });

                var log = new ExtensionRequestLog
                {
                    Id = Guid.NewGuid(),
                    CompanyId = context.CompanyId,
                    ConversationId = context.ConversationId,
                    ProviderCode = context.ProviderCode,
                    ToolName = context.ToolName,
                    RequestJson = Truncate(payload, MaxContentLength),
                    ResponseJson = Truncate(responsePayload, MaxContentLength),
                    IsSuccess = isSuccess,
                    ErrorMessage = Truncate(errorMessage, 1000),
                    RowCount = null,
                    DurationMs = stopwatch.ElapsedMilliseconds,
                    CreatedDate = startedAt,
                    UpdatedDate = now
                };

                await _extensionRequestLogRepository.AddAsync(log);
                await _extensionRequestLogRepository.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Extension HTTP request log yazılamadı. ToolName={ToolName}", context.ToolName);
            }
        }
    }

    private static async Task<string?> ReadRequestBodyAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is null)
            return null;

        var body = await request.Content.ReadAsStringAsync(cancellationToken);
        return Truncate(MaskSoapSecrets(body), MaxContentLength);
    }

    // SOAP servisleri (ör. n11) kimliği gövdede taşır; gizli anahtar log tablosuna düşmemeli.
    private static string MaskSoapSecrets(string body)
        => body.Contains("appSecret", StringComparison.Ordinal)
            ? SoapSecretPattern.Replace(body, "${open}***${close}")
            : body;

    private static async Task<string?> ReadResponseBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content is null)
            return null;

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        return Truncate(body, MaxContentLength);
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
