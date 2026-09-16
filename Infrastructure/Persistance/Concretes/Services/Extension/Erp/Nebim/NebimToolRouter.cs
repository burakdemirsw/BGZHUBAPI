using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services;
using Application.Services.Nebim;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services.Extension.Erp.Nebim;

/// <summary>
/// Veritabanındaki Nebim query kayıtlarından tool listesi üretir ve tool çalıştırır.
/// Query kataloğu şirket bazında kısa süreli önbelleklenir; her mesajda tüm tanımlar tekrar yüklenmez.
/// </summary>
public sealed class NebimToolRouter : INebimToolRouter
{
    private const int MaxCandidateToolCount = 20;
    private const int MaxSchemaDescriptionLength = 600;
    private const string ReadModelRouteType = "read_model";
    private const string IntegratorRouteType = "integrator";
    private const string QueryCacheKeyPrefix = "nebim:queries:";

    private readonly INebimQueryRepository _nebimQueryRepository;
    private readonly INebimQueryExecutionLogRepository _nebimQueryExecutionLogRepository;
    private readonly INebimQueryService _nebimQueryService;
    private readonly INebimReadModelService _nebimReadModelService;
    private readonly INebimIntegratorService _nebimIntegratorService;
    private readonly IMemoryCache _cache;
    private readonly TimeSpan _cacheDuration;

    public NebimToolRouter(
        INebimQueryRepository nebimQueryRepository,
        INebimQueryExecutionLogRepository nebimQueryExecutionLogRepository,
        INebimQueryService nebimQueryService,
        INebimReadModelService nebimReadModelService,
        INebimIntegratorService nebimIntegratorService,
        IMemoryCache cache,
        IOptions<AiChatProcessingOptions> options)
    {
        _nebimQueryRepository = nebimQueryRepository;
        _nebimQueryExecutionLogRepository = nebimQueryExecutionLogRepository;
        _nebimQueryService = nebimQueryService;
        _nebimReadModelService = nebimReadModelService;
        _nebimIntegratorService = nebimIntegratorService;
        _cache = cache;
        _cacheDuration = TimeSpan.FromSeconds(Math.Max(1, options.Value.ConfigCacheSeconds));
    }

    public async Task<NebimToolSelectionResponse> SelectToolsAsync(Guid companyId, string? userRequest, CancellationToken cancellationToken = default)
    {
        var queries = await LoadActiveQueriesAsync(companyId, cancellationToken);
        return BuildToolSelectionResponse(queries, companyId, userRequest);
    }

    public async Task<List<OpenAiTool>> GetToolsAsync(Guid companyId, string? userRequest = null, CancellationToken cancellationToken = default)
    {
        var selection = await SelectToolsAsync(companyId, userRequest, cancellationToken);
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
            var responseJson = query.RouteType.ToLowerInvariant() switch
            {
                ReadModelRouteType => await _nebimReadModelService.ExecuteAsync(query, argumentsJson, cancellationToken),
                IntegratorRouteType => await ExecuteIntegratorQueryAsync(companyId, query, argumentsJson, cancellationToken),
                _ => (await ExecuteLiveQueryAsync(companyId, query, argumentsJson, cancellationToken)).ResponseJson
            };

            var rowCount = TryResolveRowCount(responseJson);
            stopwatch.Stop();

            await LogExecutionAsync(query, companyId, conversationId, argumentsJson, responseJson, rowCount, stopwatch.ElapsedMilliseconds, true, null);

            return new NebimToolExecutionResponse(true, query.ToolName, query.QueryKey, query.RouteType, responseJson, rowCount, (int)stopwatch.ElapsedMilliseconds, null);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            await LogExecutionAsync(query, companyId, conversationId, argumentsJson, null, null, stopwatch.ElapsedMilliseconds, false, ex.Message);
            return new NebimToolExecutionResponse(false, query.ToolName, query.QueryKey, query.RouteType, "{}", null, (int)stopwatch.ElapsedMilliseconds, ex.Message);
        }
    }

    private async Task<(string ResponseJson, int? RowCount)> ExecuteLiveQueryAsync(Guid companyId, NebimQuery query, string argumentsJson, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        return await _nebimQueryService.ExecuteQueryAsync(companyId, query, document.RootElement, cancellationToken);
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
        return await _nebimIntegratorService.RunProcAsync(companyId, request, cancellationToken);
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
            RouteType = query.RouteType,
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
            .GetWhere(q => q.IsActive && (q.CompanyId == null || q.CompanyId == companyId), tracking: false)
            .Include(q => q.CategoryMappings)
                .ThenInclude(x => x.NebimQueryCategory)
            .Include(q => q.Parameters)
            .OrderBy(q => q.ToolName)
            .ToListAsync(cancellationToken);

        _cache.Set(cacheKey, queries, _cacheDuration);
        return queries;
    }

    private static NebimToolSelectionResponse BuildToolSelectionResponse(List<NebimQuery> queries, Guid companyId, string? userRequest)
    {
        var effectiveQueries = DeduplicateQueries(queries, companyId);

        if (string.IsNullOrWhiteSpace(userRequest))
        {
            return new NebimToolSelectionResponse(
                effectiveQueries.Select(MapToOpenAiTool).ToList(),
                effectiveQueries.Select(x => x.ToolName).ToList(),
                [],
                false,
                effectiveQueries.Count > 0);
        }

        var normalizedRequest = NormalizeText(userRequest);
        var categoryMatches = ResolveCategoryMatches(effectiveQueries, normalizedRequest);
        var categoryScoreLookup = categoryMatches.ToDictionary(x => x.CategoryId, x => x.Score);

        var candidateQueries = effectiveQueries
            .Select(query => new
            {
                Query = query,
                Score = CalculateToolScore(query, normalizedRequest, categoryScoreLookup)
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Query.ToolName)
            .Take(MaxCandidateToolCount)
            .Select(x => x.Query)
            .ToList();

        return new NebimToolSelectionResponse(
            candidateQueries.Select(MapToOpenAiTool).ToList(),
            candidateQueries.Select(x => x.ToolName).ToList(),
            categoryMatches.Select(x => x.CategoryName).ToList(),
            categoryMatches.Count > 0,
            candidateQueries.Count > 0);
    }

    private static List<NebimQuery> DeduplicateQueries(IEnumerable<NebimQuery> queries, Guid companyId)
    {
        return queries
            .GroupBy(q => q.ToolName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.CompanyId == companyId).ThenByDescending(x => x.CreatedDate).First())
            .ToList();
    }

    private static List<NebimToolCategoryMatch> ResolveCategoryMatches(IEnumerable<NebimQuery> queries, string normalizedRequest)
    {
        if (string.IsNullOrWhiteSpace(normalizedRequest))
            return [];

        return queries
            .SelectMany(x => x.CategoryMappings)
            .Select(x => x.NebimQueryCategory)
            .Where(x => x.IsActive)
            .GroupBy(x => x.Id)
            .Select(x => x.First())
            .Select(category => new NebimToolCategoryMatch(
                category.Id,
                category.Name,
                CalculateCategoryScore(category, normalizedRequest)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.CategoryName)
            .ToList();
    }

    private static int CalculateToolScore(NebimQuery query, string normalizedRequest, IReadOnlyDictionary<Guid, int> categoryScoreLookup)
    {
        var score = query.CategoryMappings
            .Where(x => x.NebimQueryCategory.IsActive)
            .Select(x => categoryScoreLookup.TryGetValue(x.NebimQueryCategoryId, out var categoryScore) ? categoryScore : 0)
            .Sum();

        var requestTerms = SplitSearchTerms(normalizedRequest)
            .Where(x => x.Length >= 3)
            .ToList();

        score += CalculateDirectMatchScore(normalizedRequest, query.ToolName, 12);
        score += CalculateDirectMatchScore(normalizedRequest, query.QueryKey, 10);
        score += CalculateDirectMatchScore(normalizedRequest, query.ToolDescription, 6);
        score += CalculateDirectMatchScore(normalizedRequest, query.ExamplePrompt, 6);

        var searchableText = NormalizeText($"{query.ToolName} {query.QueryKey} {query.ToolDescription} {query.ExamplePrompt}");
        score += requestTerms.Count(term => searchableText.Contains(term, StringComparison.Ordinal)) * 2;

        return score;
    }

    private static int CalculateCategoryScore(NebimQueryCategory category, string normalizedRequest)
    {
        var score = 0;
        var normalizedName = NormalizeText(category.Name);

        if (!string.IsNullOrWhiteSpace(normalizedName) && normalizedRequest.Contains(normalizedName, StringComparison.Ordinal))
            score += 10;

        foreach (var keyword in SplitSearchTerms(category.Keywords))
        {
            if (normalizedRequest.Contains(keyword, StringComparison.Ordinal))
                score += 5;
        }

        foreach (var token in SplitSearchTerms(category.Name))
        {
            if (token.Length >= 3 && normalizedRequest.Contains(token, StringComparison.Ordinal))
                score += 1;
        }

        return score;
    }

    private static int CalculateDirectMatchScore(string normalizedRequest, string? source, int weight)
    {
        var normalizedSource = NormalizeText(source);
        return !string.IsNullOrWhiteSpace(normalizedSource) && normalizedRequest.Contains(normalizedSource, StringComparison.Ordinal)
            ? weight
            : 0;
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

    private static IEnumerable<string> SplitSearchTerms(string? value)
    {
        return NormalizeText(value)
            .Split([' ', ',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal);
    }

    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var chars = value
            .Trim()
            .ToLowerInvariant()
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ')
            .ToArray();

        return new string(chars);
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

    private sealed record NebimToolCategoryMatch(Guid CategoryId, string CategoryName, int Score);
}
