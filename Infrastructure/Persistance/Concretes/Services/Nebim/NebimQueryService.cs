using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;
using Application.Services.Nebim;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Nebim;

/// <summary>
/// Nebim ERP SQL sorguları için Dapper tabanlı read-only servis. Multi-tenant: connection string
/// her çağrıda INebimConnectionResolver üzerinden CompanyId'ye göre çözülür.
/// </summary>
public sealed class NebimQueryService : INebimQueryService
{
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

    private readonly INebimConnectionResolver _connectionResolver;
    private readonly ILogger<NebimQueryService> _logger;

    public NebimQueryService(INebimConnectionResolver connectionResolver, ILogger<NebimQueryService> logger)
    {
        ArgumentNullException.ThrowIfNull(connectionResolver);
        ArgumentNullException.ThrowIfNull(logger);
        _connectionResolver = connectionResolver;
        _logger = logger;
    }

    public async Task<IReadOnlyList<NebimOrderDto>> GetOrderAsync(Guid companyId, string search, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(search))
            throw new ArgumentException("Search parametresi boş olamaz.", nameof(search));

        var connectionString = await _connectionResolver.ResolveAsync(companyId, cancellationToken).ConfigureAwait(false);

        await using var connection = new SqlConnection(connectionString);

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
}
