using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services;
using Application.Services.Nebim;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Nebim;

/// <summary>
/// Veritabanındaki Nebim query kayıtlarından tool listesi üretir ve tool çalıştırır.
/// </summary>
public sealed class NebimToolRouter : INebimToolRouter
{
    private readonly INebimQueryRepository _nebimQueryRepository;
    private readonly INebimQueryExecutionLogRepository _nebimQueryExecutionLogRepository;
    private readonly INebimQueryService _nebimQueryService;
    private readonly INebimReadModelService _nebimReadModelService;

    public NebimToolRouter(
        INebimQueryRepository nebimQueryRepository,
        INebimQueryExecutionLogRepository nebimQueryExecutionLogRepository,
        INebimQueryService nebimQueryService,
        INebimReadModelService nebimReadModelService)
    {
        _nebimQueryRepository = nebimQueryRepository;
        _nebimQueryExecutionLogRepository = nebimQueryExecutionLogRepository;
        _nebimQueryService = nebimQueryService;
        _nebimReadModelService = nebimReadModelService;
    }

    public async Task<List<OpenAiTool>> GetToolsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var queries = await _nebimQueryRepository
            .GetWhere(q => q.IsActive && (q.CompanyId == null || q.CompanyId == companyId), tracking: false)
            .Include(q => q.Parameters)
            .OrderBy(q => q.ToolName)
            .ToListAsync(cancellationToken);

        return queries
            .GroupBy(q => q.ToolName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.CompanyId == companyId).ThenByDescending(x => x.CreatedDate).First())
            .Select(MapToOpenAiTool)
            .ToList();
    }

    public async Task<NebimToolExecutionResponse> ExecuteToolAsync(Guid companyId, string toolName, string argumentsJson, Guid? conversationId = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);

        var query = await _nebimQueryRepository
            .GetWhere(q => q.IsActive && q.ToolName == toolName && (q.CompanyId == null || q.CompanyId == companyId), tracking: false)
            .Include(q => q.Parameters)
            .OrderByDescending(q => q.CompanyId == companyId)
            .ThenByDescending(q => q.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Active Nebim query not found for tool: {toolName}");

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var responseJson = query.RouteType.Equals("read_model", StringComparison.OrdinalIgnoreCase)
                ? await _nebimReadModelService.ExecuteAsync(query, argumentsJson, cancellationToken)
                : (await ExecuteLiveQueryAsync(companyId, query, argumentsJson, cancellationToken)).ResponseJson;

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
            properties[parameter.JsonName] = new OpenAiPropertyDefinition
            {
                Type = MapToOpenAiType(parameter.DataType),
                Description = parameter.Description
            };

            if (parameter.IsRequired)
                required.Add(parameter.JsonName);
        }

        return new OpenAiTool
        {
            Type = "function",
            Name = query.ToolName,
            Description = query.ToolDescription,
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = properties,
                Required = required
            }
        };
    }

    private static string MapToOpenAiType(string dataType)
    {
        return dataType.ToLowerInvariant() switch
        {
            "int" or "integer" => "integer",
            "decimal" or "double" or "float" => "number",
            "bool" or "boolean" => "boolean",
            _ => "string"
        };
    }
}
