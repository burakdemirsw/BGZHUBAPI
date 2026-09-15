using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;
using Application.Services.Nebim;
using Dapper;
using Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Extension.Erp.Nebim;

/// <summary>
/// Nebim ERP SQL sorguları için Dapper tabanlı read-only servis.
/// Connection string appsettings içindeki ConnectionStrings:NebimDb kaydından alınır.
/// </summary>
public sealed class NebimQueryService : INebimQueryService
{
    private const string HealthCheckSql = "SELECT 1";

    private const string GetOrderSql = @"
SELECT
    NebimOrderNumber = OrderNumber,
    OrderDate,
    OrderTime,
    cdCurrAccDesc.CurrAccCode,
    cdCurrAccDesc.CurrAccDescription
FROM trOrderHeader
INNER JOIN cdCurrAccDesc
    ON cdCurrAccDesc.CurrAccCode = trOrderHeader.CurrAccCode
WHERE OrderNumber = @search
   OR DocumentNumber = @search";

    private readonly string _connectionString;
    private readonly ILogger<NebimQueryService> _logger;

    public NebimQueryService(IConfiguration configuration, ILogger<NebimQueryService> logger)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);

        _connectionString = configuration.GetConnectionString("NebimDb")
            ?? throw new InvalidOperationException("ConnectionStrings:NebimDb tanımlı değil.");
        _logger = logger;
    }

    public async Task<bool> CanAccessAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(_connectionString);

        var command = new CommandDefinition(
            HealthCheckSql,
            commandTimeout: 5,
            cancellationToken: cancellationToken);

        try
        {
            var result = await connection.ExecuteScalarAsync<int>(command).ConfigureAwait(false);
            return result == 1;
        }
        catch (SqlException ex)
        {
            _logger.LogWarning(ex, "NebimDb erişim kontrolü başarısız.");
            return false;
        }
    }

    public async Task<IReadOnlyList<NebimOrderDto>> GetOrderAsync(Guid companyId, string search, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(search))
            throw new ArgumentException("Search parametresi boş olamaz.", nameof(search));

        EnsureSafeInput(search, nameof(search));

        await using var connection = new SqlConnection(_connectionString);

        var command = new CommandDefinition(
            GetOrderSql,
            parameters: new { search },
            commandTimeout: 30,
            cancellationToken: cancellationToken);

        try
        {
            var rows = await connection.QueryAsync<NebimOrderDto>(command).ConfigureAwait(false);
            return rows.ToList();
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Nebim GetOrder sorgusu başarısız. CompanyId={CompanyId}, Search={Search}", companyId, search);
            throw;
        }
    }

    public async Task<(string ResponseJson, int? RowCount)> ExecuteQueryAsync(Guid companyId, NebimQuery query, JsonElement arguments, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!query.IsActive)
            throw new InvalidOperationException($"Nebim query is not active: {query.ToolName}");

        if (!query.IsReadOnly)
            throw new InvalidOperationException($"Nebim query must be read-only: {query.ToolName}");

        EnsureReadOnlyQuery(query.QueryText);

        var sqlParameters = new DynamicParameters();
        foreach (var parameter in query.Parameters.OrderBy(x => x.SortOrder))
        {
            if (TryGetJsonValue(arguments, parameter.JsonName, out var valueText))
            {
                EnsureSafeInput(valueText, parameter.JsonName);
                sqlParameters.Add(parameter.ParameterName, ConvertParameterValue(valueText, parameter.DataType));
                continue;
            }

            if (!string.IsNullOrWhiteSpace(parameter.DefaultValue))
            {
                EnsureSafeInput(parameter.DefaultValue, parameter.JsonName);
                sqlParameters.Add(parameter.ParameterName, ConvertParameterValue(parameter.DefaultValue, parameter.DataType));
                continue;
            }

            if (parameter.IsRequired)
                throw new ArgumentException($"Missing required parameter: {parameter.JsonName}", parameter.JsonName);

            sqlParameters.Add(parameter.ParameterName, null);
        }

        if (query.MaxRows.HasValue && !arguments.TryGetProperty("max_rows", out _))
            sqlParameters.Add("max_rows", query.MaxRows.Value);

        await using var connection = new SqlConnection(_connectionString);
        var command = new CommandDefinition(
            query.QueryText,
            parameters: sqlParameters,
            commandTimeout: query.TimeoutSeconds > 0 ? query.TimeoutSeconds : 30,
            cancellationToken: cancellationToken);

        var rows = (await connection.QueryAsync(command).ConfigureAwait(false)).ToList();
        return (JsonSerializer.Serialize(rows), rows.Count);
    }

    private static bool TryGetJsonValue(JsonElement arguments, string jsonName, out string? value)
    {
        value = null;

        if (!arguments.TryGetProperty(jsonName, out var property))
            return false;

        value = property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.GetRawText(),
            JsonValueKind.True => bool.TrueString,
            JsonValueKind.False => bool.FalseString,
            _ => property.GetRawText()
        };

        return true;
    }

    private static object? ConvertParameterValue(string? value, string dataType)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return dataType.ToLowerInvariant() switch
        {
            "int" or "integer" => int.Parse(value),
            "decimal" => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
            "guid" => Guid.Parse(value),
            "bool" or "boolean" => bool.Parse(value),
            "datetime" => DateTime.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
            _ => value
        };
    }

    private static void EnsureReadOnlyQuery(string queryText)
    {
        if (string.IsNullOrWhiteSpace(queryText))
            throw new InvalidOperationException("Nebim query text is empty.");

        var trimmed = queryText.Trim();
        if (trimmed.EndsWith(';'))
            trimmed = trimmed[..^1].TrimEnd();

        if (trimmed.Contains(';'))
            throw new InvalidOperationException("Nebim query must contain a single statement.");

        var normalized = trimmed.ToLowerInvariant();
        var blockedKeywords = new[]
        {
            "insert ", "update ", "delete ", "merge ", "drop ", "alter ", "truncate ", "create ",
            "grant ", "revoke ", "deny ", "xp_", "sp_", "--", "/*", "*/"
        };

        //if (blockedKeywords.Any(normalized.Contains))
        //    throw new InvalidOperationException("Only read-only Nebim queries are allowed.");

        if (!normalized.StartsWith("select") && !normalized.StartsWith("with") && !normalized.StartsWith("exec"))
            throw new InvalidOperationException("Nebim query must start with SELECT, WITH, or EXEC.");
    }

    private static void EnsureSafeInput(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        var normalized = value.ToLowerInvariant();
        var blockedPatterns = new[] { "--", ";", "/*", "*/", " xp_", " sp_" };

        if (blockedPatterns.Any(normalized.Contains))
            throw new ArgumentException($"Invalid SQL input detected for parameter: {parameterName}", parameterName);
    }
}
