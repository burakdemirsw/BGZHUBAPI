using Ai.Application.DTOs.Ai;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Repositories;
using Ai.Application.Services;
using Extension.Application.Services.Nebim;
using Ai.Domain.Entities;
using Extension.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;
/// <summary>
/// Veritabanındaki Nebim query kayıtlarından tool listesi üretir ve tool'u NebimIntegrator RunProc ile çalıştırır.
/// Nebim veritabanına doğrudan bağlanılmaz; ProcedureName'i olmayan sorgu modele sunulmaz.
/// Query kataloğu şirket bazında kısa süreli önbelleklenir; her mesajda tüm tanımlar tekrar yüklenmez.
/// </summary>
public sealed class NebimToolRouter : INebimToolRouter
{
    private const int MaxSchemaDescriptionLength = 600;
    private const string IntegratorRouteType = "integrator";
    private const string QueryCacheKeyPrefix = "nebim:queries:";

    private readonly INebimQueryRepository _nebimQueryRepository;
    private readonly INebimQueryExecutionLogRepository _nebimQueryExecutionLogRepository;
    private readonly INebimIntegratorService _nebimIntegratorService;
    private readonly IMemoryCache _cache;
    private readonly TimeSpan _cacheDuration;

    public NebimToolRouter(
        INebimQueryRepository nebimQueryRepository,
        INebimQueryExecutionLogRepository nebimQueryExecutionLogRepository,
        INebimIntegratorService nebimIntegratorService,
        IMemoryCache cache,
        IOptions<AiChatProcessingOptions> options)
    {
        _nebimQueryRepository = nebimQueryRepository;
        _nebimQueryExecutionLogRepository = nebimQueryExecutionLogRepository;
        _nebimIntegratorService = nebimIntegratorService;
        _cache = cache;
        _cacheDuration = TimeSpan.FromSeconds(Math.Max(1, options.Value.ConfigCacheSeconds));
    }

    public async Task<NebimToolSelectionResponse> SelectToolsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var queries = await LoadActiveQueriesAsync(companyId, cancellationToken);
        return BuildToolSelectionResponse(queries, companyId);
    }

    public async Task<List<OpenAiTool>> GetToolsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var selection = await SelectToolsAsync(companyId, cancellationToken);
        return selection.Tools;
    }

    public async Task<List<OpenAiTool>> GetToolsByNamesAsync(Guid companyId, IEnumerable<string> toolNames, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(toolNames);

        var requestedToolNames = toolNames
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (requestedToolNames.Count == 0)
            return [];

        var queries = await LoadActiveQueriesAsync(companyId, cancellationToken);
        return DeduplicateQueries(queries, companyId)
            .Where(query => requestedToolNames.Contains(query.ToolName))
            .OrderBy(query => query.ToolName)
            .Select(MapToOpenAiTool)
            .ToList();
    }

    public async Task<NebimToolExecutionResponse> ExecuteToolAsync(Guid companyId, string toolName, string argumentsJson, Guid? conversationId = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);

        var queries = await LoadActiveQueriesAsync(companyId, cancellationToken);
        var query = DeduplicateQueries(queries, companyId)
            .FirstOrDefault(q => string.Equals(q.ToolName, toolName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Active Nebim query not found for tool: {toolName}");

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var responseJson = await ExecuteIntegratorQueryAsync(companyId, query, argumentsJson, cancellationToken);

            var rowCount = TryResolveRowCount(responseJson);
            stopwatch.Stop();

            await LogExecutionAsync(query, companyId, conversationId, argumentsJson, responseJson, rowCount, stopwatch.ElapsedMilliseconds, true, null);

            return new NebimToolExecutionResponse(true, query.ToolName, query.QueryKey, IntegratorRouteType, responseJson, rowCount, (int)stopwatch.ElapsedMilliseconds, null);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            await LogExecutionAsync(query, companyId, conversationId, argumentsJson, null, null, stopwatch.ElapsedMilliseconds, false, ex.Message);
            return new NebimToolExecutionResponse(false, query.ToolName, query.QueryKey, IntegratorRouteType, "{}", null, (int)stopwatch.ElapsedMilliseconds, ex.Message);
        }
    }

    /// <summary>
    /// ProcedureName alanını Nebim'de tanımlı ProcName olarak kullanıp Integrator RunProc ile çalıştırır.
    /// </summary>
    private async Task<string> ExecuteIntegratorQueryAsync(Guid companyId, NebimQuery query, string argumentsJson, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        var arguments = document.RootElement;

        var parameters = new List<NebimProcParameter>();
        foreach (var parameter in query.Parameters.OrderBy(p => p.SortOrder))
        {
            var value = TryGetArgumentValue(arguments, parameter.JsonName)
                ?? (string.IsNullOrWhiteSpace(parameter.DefaultValue) ? null : parameter.DefaultValue);

            if (value is null && parameter.IsRequired)
                throw new ArgumentException($"Missing required parameter: {parameter.JsonName}", parameter.JsonName);

            parameters.Add(new NebimProcParameter(parameter.ParameterName.TrimStart('@'), value ?? string.Empty));
        }

        if (string.IsNullOrWhiteSpace(query.ProcedureName))
            throw AppErrors.NebimProcNameRequired;

        var request = new NebimRunProcRequest(query.ProcedureName.Trim(), parameters);
        var responseJson = await _nebimIntegratorService.RunProcAsync(companyId, request, cancellationToken);
        return NebimResponseNormalizer.Normalize(responseJson);
    }

    private static string? TryGetArgumentValue(JsonElement arguments, string jsonName)
    {
        if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(jsonName, out var property))
            return null;

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.True => "1",
            JsonValueKind.False => "0",
            _ => property.GetRawText()
        };
    }

    private async Task LogExecutionAsync(
        NebimQuery query,
        Guid companyId,
        Guid? conversationId,
        string? requestJson,
        string? responseJson,
        int? rowCount,
        long durationMs,
        bool isSuccess,
        string? error)
    {
        var log = new NebimQueryExecutionLog
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            ConversationId = conversationId,
            NebimQueryId = query.Id,
            ToolName = query.ToolName,
            QueryKey = query.QueryKey,
            RouteType = IntegratorRouteType,
            RequestJson = requestJson,
            ResponseJson = responseJson,
            RowCount = rowCount,
            DurationMs = (int)durationMs,
            IsSuccess = isSuccess,
            ErrorMessage = error,
            CreatedDate = DateTime.Now,
            UpdatedDate = DateTime.Now
        };

        await _nebimQueryExecutionLogRepository.AddAsync(log);
        await _nebimQueryExecutionLogRepository.SaveChangesAsync();
    }

    private static int? TryResolveRowCount(string responseJson)
    {
        if (string.IsNullOrWhiteSpace(responseJson))
            return null;

        try
        {
            using var document = JsonDocument.Parse(responseJson);
            return document.RootElement.ValueKind switch
            {
                JsonValueKind.Array => document.RootElement.GetArrayLength(),
                JsonValueKind.Object when document.RootElement.TryGetProperty("count", out var countElement) && countElement.TryGetInt32(out var count) => count,
                _ => null
            };
        }
        catch
        {
            return null;
        }
    }

    private static OpenAiTool MapToOpenAiTool(NebimQuery query)
    {
        var properties = new Dictionary<string, OpenAiPropertyDefinition>(StringComparer.OrdinalIgnoreCase);
        var required = new List<string>();

        foreach (var parameter in query.Parameters.OrderBy(p => p.SortOrder))
        {
            properties[parameter.JsonName] = MapToOpenAiPropertyDefinition(parameter);

            if (parameter.IsRequired)
                required.Add(parameter.JsonName);
        }

        return new OpenAiTool
        {
            Type = "function",
            Name = query.ToolName,
            Description = BuildToolDescription(query),
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = properties,
                Required = required
            }
        };
    }

    /// <summary>
    /// Şirketin aktif query kataloğunu döner. Sonuç salt okunur kullanılır ve önbelleklenir.
    /// </summary>
    private async Task<List<NebimQuery>> LoadActiveQueriesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var cacheKey = QueryCacheKeyPrefix + companyId;
        if (_cache.TryGetValue(cacheKey, out List<NebimQuery>? cached) && cached is not null)
            return cached;

        var queries = await _nebimQueryRepository
            .GetWhere(q => q.IsActive && (q.CompanyId == null || q.CompanyId == companyId) && q.ProcedureName != null && q.ProcedureName != "", tracking: false)
            .Include(q => q.CategoryMappings)
                .ThenInclude(x => x.NebimQueryCategory)
            .Include(q => q.Parameters)
            .OrderBy(q => q.ToolName)
            .ToListAsync(cancellationToken);

        _cache.Set(cacheKey, queries, _cacheDuration);
        return queries;
    }

    /// <summary>
    /// Mesaja göre ön eleme yapılmaz; şirketin tüm aktif tool'ları modele sunulur, seçimi model yapar.
    /// </summary>
    private static NebimToolSelectionResponse BuildToolSelectionResponse(List<NebimQuery> queries, Guid companyId)
    {
        var effectiveQueries = DeduplicateQueries(queries, companyId);

        return new NebimToolSelectionResponse(
            effectiveQueries.Select(MapToOpenAiTool).ToList(),
            effectiveQueries.Select(x => x.ToolName).ToList(),
            [],
            false,
            effectiveQueries.Count > 0);
    }

    private static List<NebimQuery> DeduplicateQueries(IEnumerable<NebimQuery> queries, Guid companyId)
    {
        return queries
            .GroupBy(q => q.ToolName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.CompanyId == companyId).ThenByDescending(x => x.CreatedDate).First())
            .ToList();
    }

    private static string BuildToolDescription(NebimQuery query)
    {
        var categoryNames = query.CategoryMappings
            .Where(x => x.NebimQueryCategory.IsActive)
            .Select(x => x.NebimQueryCategory.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();

        var schemaHint = BuildSchemaHint(query.SchemaJson);

        if (categoryNames.Count == 0)
        {
            if (string.IsNullOrWhiteSpace(schemaHint))
                return query.ToolDescription;

            return $"{query.ToolDescription} | ResponseSchema: {schemaHint}";
        }

        if (string.IsNullOrWhiteSpace(schemaHint))
            return $"{query.ToolDescription} | Kategoriler: {string.Join(", ", categoryNames)}";

        return $"{query.ToolDescription} | Kategoriler: {string.Join(", ", categoryNames)} | ResponseSchema: {schemaHint}";
    }

    private static string? BuildSchemaHint(string? schemaJson)
    {
        if (string.IsNullOrWhiteSpace(schemaJson))
            return null;

        try
        {
            using var document = JsonDocument.Parse(schemaJson);
            var root = document.RootElement;

            var compact = root.ValueKind switch
            {
                JsonValueKind.Object when root.TryGetProperty("properties", out var propertiesElement)
                    => BuildPropertiesHint(propertiesElement),
                JsonValueKind.Object when root.TryGetProperty("columns", out var columnsElement)
                    => BuildColumnsHint(columnsElement),
                _ => root.GetRawText()
            };

            if (string.IsNullOrWhiteSpace(compact))
                return null;

            return compact.Length <= MaxSchemaDescriptionLength
                ? compact
                : compact[..MaxSchemaDescriptionLength] + "...";
        }
        catch (JsonException)
        {
            var compact = schemaJson.Trim();
            return compact.Length <= MaxSchemaDescriptionLength
                ? compact
                : compact[..MaxSchemaDescriptionLength] + "...";
        }
    }

    private static string? BuildPropertiesHint(JsonElement propertiesElement)
    {
        if (propertiesElement.ValueKind != JsonValueKind.Object)
            return null;

        var fields = new List<string>();
        foreach (var prop in propertiesElement.EnumerateObject())
        {
            var typeText = prop.Value.ValueKind == JsonValueKind.Object &&
                           prop.Value.TryGetProperty("type", out var typeElement)
                ? typeElement.GetString()
                : null;

            fields.Add(string.IsNullOrWhiteSpace(typeText)
                ? prop.Name
                : $"{prop.Name}:{typeText}");
        }

        return fields.Count == 0 ? null : string.Join(", ", fields);
    }

    private static string? BuildColumnsHint(JsonElement columnsElement)
    {
        if (columnsElement.ValueKind != JsonValueKind.Array)
            return null;

        var columns = new List<string>();
        foreach (var item in columnsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;

            var name = item.TryGetProperty("name", out var nameElement)
                ? nameElement.GetString()
                : null;
            var type = item.TryGetProperty("type", out var typeElement)
                ? typeElement.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(name))
                continue;

            columns.Add(string.IsNullOrWhiteSpace(type)
                ? name
                : $"{name}:{type}");
        }

        return columns.Count == 0 ? null : string.Join(", ", columns);
    }

    private static OpenAiPropertyDefinition MapToOpenAiPropertyDefinition(NebimQueryParameter parameter)
    {
        var normalizedDataType = parameter.DataType.Trim().ToLowerInvariant();
        var property = normalizedDataType switch
        {
            "int" or "integer" or "long" or "short" => new OpenAiPropertyDefinition
            {
                Type = "integer"
            },
            "decimal" or "double" or "float" => new OpenAiPropertyDefinition
            {
                Type = "number"
            },
            "bool" or "boolean" => new OpenAiPropertyDefinition
            {
                Type = "boolean"
            },
            "guid" or "uuid" => new OpenAiPropertyDefinition
            {
                Type = "string",
                Format = "uuid"
            },
            "date" => new OpenAiPropertyDefinition
            {
                Type = "string",
                Format = "date"
            },
            "datetime" => new OpenAiPropertyDefinition
            {
                Type = "string",
                Format = "date-time"
            },
            "time" => new OpenAiPropertyDefinition
            {
                Type = "string",
                Format = "time"
            },
            _ => new OpenAiPropertyDefinition
            {
                Type = "string"
            }
        };

        property.Description = parameter.Description;
        return property;
    }
}
