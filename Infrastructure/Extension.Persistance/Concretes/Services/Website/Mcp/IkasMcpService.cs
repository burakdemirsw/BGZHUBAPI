using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Extension.Persistance.Concretes.Services.Website.RateLimit;
using Microsoft.Extensions.Caching.Memory;

namespace Extension.Persistance.Concretes.Services.Website.Mcp;

/// <inheritdoc />
public sealed partial class IkasMcpService(
    McpHttpClient mcpClient,
    IMarketplaceCredentialProvider credentialProvider,
    IkasRequestLimiter requestLimiter,
    IMemoryCache cache) : IIkasMcpService
{
    private const string ProviderCode = "ikas";
    private const string ProviderName = "İkas";
    private const string TokenKey = "mcp_token";
    private const string StoreNameKey = "store_name";
    private const string ListTool = "list";
    private const string SchemaTool = "introspect";
    private const string QueryTool = "query";
    private const string ExecuteTool = "execute";
    private const string MerchantQuery = "query getMerchant { getMerchant { id } }";

    private static readonly Uri Endpoint = new("https://api.myikas.com/api/v2/admin/mcp");
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    // İşlem listesi ve şemalar mağazaya göre değişmez; İkas sürüm çıkardıkça değişir.
    private static readonly TimeSpan CatalogCacheDuration = TimeSpan.FromHours(6);

    private sealed record OperationList(List<IkasMcpOperation>? Operations);

    private sealed record StoreAccess(string StoreName, string Token);

    /// <inheritdoc />
    public async Task<IReadOnlyList<IkasMcpOperation>> GetOperationsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var json = await GetCatalogTextAsync(companyId, ListTool, new Dictionary<string, string>(), cancellationToken);
        return Parse(json).Deserialize<OperationList>(JsonOptions)?.Operations ?? [];
    }

    /// <inheritdoc />
    public async Task<string> GetSchemaAsync(
        Guid companyId, string operationName, IReadOnlyCollection<string>? typeNames = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(operationName))
            throw AppErrors.IkasMcpOperationNameRequired;

        var arguments = new Dictionary<string, string> { ["operationName"] = operationName.Trim() };
        return GraphQlSchemaText.Build(await GetCatalogTextAsync(companyId, SchemaTool, arguments, cancellationToken), typeNames);
    }

    /// <inheritdoc />
    public Task<JsonElement> QueryAsync(Guid companyId, IkasMcpRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (IsChange(request))
            throw AppErrors.IkasMcpQueryOnly;

        IkasOrderQueryGuard.Validate(request.Query ?? string.Empty, ReadVariables(request.Variables), DateTimeOffset.UtcNow);
        return RunAsync(companyId, QueryTool, request, cancellationToken);
    }

    /// <inheritdoc />
    public Task<JsonElement> ExecuteAsync(Guid companyId, IkasMcpRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsChange(request))
            throw AppErrors.IkasMcpChangeRequired;

        return RunAsync(companyId, ExecuteTool, request, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string?> FindMerchantIdAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        if (await FindAccessAsync(companyId, cancellationToken) is null)
            return null;

        var data = await QueryAsync(companyId, new IkasMcpRequest(MerchantQuery), cancellationToken);
        return data.GetProperty("getMerchant").GetProperty("id").GetString();
    }

    /// <inheritdoc />
    public string? FindChangeError(IkasMcpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            if (!IsChange(request))
                return AppErrors.IkasMcpChangeRequired.Message;

            ReadOperationName(request);
            ReadVariables(request.Variables);
            return null;
        }
        catch (AppException ex)
        {
            return ex.Message;
        }
    }

    private static bool IsChange(IkasMcpRequest request)
        => !string.IsNullOrWhiteSpace(request.Query) && GraphQlOperationGuard.ResolveToolType(request.Query) == ExtensionToolTypes.Write;

    private async Task<JsonElement> RunAsync(Guid companyId, string toolName, IkasMcpRequest request, CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, string>
        {
            ["query"] = request.Query ?? string.Empty,
            ["operationName"] = ReadOperationName(request)
        };
        if (ReadVariables(request.Variables) is { } variables)
            arguments["variables"] = variables.ToJsonString();

        var access = await GetAccessAsync(companyId, cancellationToken);
        var result = Parse(await CallAsync(access, toolName, arguments, cancellationToken));
        if (ReadErrors(result) is { } errors)
        {
            requestLimiter.For(access.StoreName).ReportFailure();
            throw AppErrors.ExtensionGraphQlFailed(ProviderName, errors);
        }

        return JsonSerializer.SerializeToElement(GraphQlTimestamps.ToResponse(JsonNode.Parse(result.GetRawText())));
    }

    private async Task<string> GetCatalogTextAsync(
        Guid companyId, string toolName, Dictionary<string, string> arguments, CancellationToken cancellationToken)
    {
        // Önbellek ortaktır; anahtarı olmayan şirket listeyi görüp işlemi çalıştırabileceğini sanmasın.
        var access = await GetAccessAsync(companyId, cancellationToken);

        var cacheKey = $"ikas-mcp:{toolName}:{string.Join(',', arguments.Values)}";
        return cache.TryGetValue(cacheKey, out string? cached) && cached is not null
            ? cached
            : cache.Set(cacheKey, await CallAsync(access, toolName, arguments, cancellationToken), CatalogCacheDuration);
    }

    private async Task<string> CallAsync(StoreAccess access, string toolName, Dictionary<string, string> arguments, CancellationToken cancellationToken)
    {
        var server = new McpServer(
            ProviderName, Endpoint, access.Token, IkasRateLimitHandler.LoggedClientName,
            request => IkasRateLimitHandler.SetStoreName(request, access.StoreName));

        var output = await mcpClient.CallToolAsync(server, toolName, arguments, cancellationToken);
        if (!output.IsError)
            return output.Text;

        requestLimiter.For(access.StoreName).ReportFailure();
        throw AppErrors.McpCallFailed(ProviderName, output.Text);
    }

    private async Task<StoreAccess> GetAccessAsync(Guid companyId, CancellationToken cancellationToken)
        => await FindAccessAsync(companyId, cancellationToken) ?? throw AppErrors.IkasMcpTokenMissing;

    /// <summary>İkas panelinden başlığıyla kopyalanan ("Authorization: mcp_…") anahtar da kabul edilir.</summary>
    private async Task<StoreAccess?> FindAccessAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        return credentials.Get(TokenKey) is { } token
            ? new StoreAccess(
                IkasService.NormalizeStoreName(credentials.Require(StoreNameKey)),
                AuthorizationHeaderPattern().Replace(token, string.Empty).Trim())
            : null;
    }

    private static string ReadOperationName(IkasMcpRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            throw AppErrors.ExtensionGraphQlQueryRequired;

        var match = OperationNamePattern().Match(request.Query);
        return match.Success ? match.Groups["name"].Value : throw AppErrors.IkasMcpOperationNameRequired;
    }

    /// <summary>Değişkenler, tarihleri İkas'ın beklediği milisaniyeye çevrilmiş olarak; yoksa null.</summary>
    private static JsonObject? ReadVariables(JsonElement? variables)
    {
        if (variables is not { } element || element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return null;

        var isText = element.ValueKind == JsonValueKind.String;
        if (isText && string.IsNullOrWhiteSpace(element.GetString()))
            return null;

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(isText ? element.GetString()! : element.GetRawText());
        }
        catch (JsonException)
        {
            throw AppErrors.IkasMcpInvalidVariables;
        }

        return GraphQlTimestamps.ToRequest(node) as JsonObject ?? throw AppErrors.IkasMcpInvalidVariables;
    }

    private static JsonElement Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw AppErrors.McpCallFailed(ProviderName, "yanıt okunamadı");
        }
    }

    private static string? ReadErrors(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty("errors", out var errors)
            || errors.ValueKind != JsonValueKind.Array || errors.GetArrayLength() == 0)
            return null;

        return string.Join("; ", errors.EnumerateArray()
            .Take(5)
            .Select(error => error.TryGetProperty("message", out var message) ? message.ToString() : error.GetRawText()));
    }

    [GeneratedRegex(@"\b(?:query|mutation)\s+(?<name>[_A-Za-z]\w*)")]
    private static partial Regex OperationNamePattern();

    [GeneratedRegex(@"^\s*Authorization\s*:\s*", RegexOptions.IgnoreCase)]
    private static partial Regex AuthorizationHeaderPattern();
}
