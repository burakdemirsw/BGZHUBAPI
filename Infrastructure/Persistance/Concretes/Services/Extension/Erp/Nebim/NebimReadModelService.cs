using System.Threading;
using System.Threading.Tasks;
using Application.Services.Nebim;
using Domain.Entities;

namespace Persistance.Concretes.Services.Extension.Erp.Nebim;

/// <summary>
/// Read model route edilen Nebim sorgularını yürütür.
/// Şimdilik aynı dinamik query mekanizmasını kullanır.
/// </summary>
public sealed class NebimReadModelService : INebimReadModelService
{
    private readonly INebimQueryService _nebimQueryService;

    public NebimReadModelService(INebimQueryService nebimQueryService)
    {
        _nebimQueryService = nebimQueryService;
    }

    public async Task<string> ExecuteAsync(NebimQuery query, string argumentsJson, CancellationToken cancellationToken = default)
    {
        using var document = System.Text.Json.JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        var result = await _nebimQueryService.ExecuteQueryAsync(query.CompanyId ?? System.Guid.Empty, query, document.RootElement, cancellationToken);
        return result.ResponseJson;
    }
}
