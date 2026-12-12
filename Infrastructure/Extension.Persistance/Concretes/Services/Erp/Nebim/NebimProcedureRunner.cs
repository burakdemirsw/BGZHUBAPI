using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>
/// Nebim'deki prosedürü Integrator RunProc ile çalıştırıp yanıtı araç sonucuna çevirir: tarihler okunur metne döner, sayfalama
/// kolonları satırlardan ayrılır. Hata fırlatılmaz; başarısız sonuç olarak döner ve loglanır.
/// </summary>
public sealed class NebimProcedureRunner(INebimIntegratorService nebimIntegratorService, ILogger<NebimProcedureRunner> logger)
{
    private const string IntegratorRouteType = "integrator";

    /// <param name="buildRequest">Prosedür adı ve parametreleri; eksik parametre gibi hatalar da başarısız sonuç olur.</param>
    public async Task<NebimToolExecutionResponse> RunAsync(
        Guid companyId,
        string toolName,
        string queryKey,
        Func<NebimRunProcRequest> buildRequest,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(buildRequest);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var rawResponseJson = NebimResponseNormalizer.Normalize(
                await nebimIntegratorService.RunProcAsync(companyId, buildRequest(), cancellationToken));
            var (responseJson, totalCount) = NebimPagingColumnReader.Extract(rawResponseJson);

            return new NebimToolExecutionResponse(
                true, toolName, queryKey, IntegratorRouteType, responseJson, TryResolveRowCount(responseJson), (int)stopwatch.ElapsedMilliseconds, null)
            {
                TotalCount = totalCount
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nebim sorgusu başarısız. CompanyId={CompanyId}, Tool={ToolName}", companyId, toolName);
            return new NebimToolExecutionResponse(
                false, toolName, queryKey, IntegratorRouteType, "{}", null, (int)stopwatch.ElapsedMilliseconds, ex.Message);
        }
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
        catch (JsonException)
        {
            return null;
        }
    }
}
