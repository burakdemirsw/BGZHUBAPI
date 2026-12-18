using System;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>
/// Nebim'deki prosedürü çalıştırıp yanıtı araç sonucuna çevirir: tarihler okunur metne döner, sayfalama kolonları satırlardan
/// ayrılır. Nebim'de bulunamayan prosedür kurulabiliyorsa kurulup bir kez daha denenir. Hata
/// fırlatılmaz; başarısız sonuç olarak döner ve loglanır.
/// </summary>
public sealed class NebimProcedureRunner(
    INebimClient nebimClient,
    NebimMissingProcedureRecovery missingProcedureRecovery,
    ILogger<NebimProcedureRunner> logger)
{
    private const string IntegratorRouteType = "integrator";

    /// <summary>Hata metni modele ve sohbete gider: uzun yığın dökümü sonraki her turda yeniden okunmasın.</summary>
    private const int MaxErrorLength = 600;

    private const string UnreachableMessage = "Nebim'e ulaşılamadı ya da yanıt zamanında gelmedi. Biraz sonra yeniden deneyin.";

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
            var rawResponseJson = NebimResponseNormalizer.Normalize(await RunProcAsync(companyId, buildRequest(), cancellationToken));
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
                false, toolName, queryKey, IntegratorRouteType, "{}", null, (int)stopwatch.ElapsedMilliseconds, DescribeError(ex));
        }
    }

    /// <summary>
    /// Modele gidecek hata metni. Ağ ve zaman aşımı hatalarının metni sunucu adresi taşır, yerine genel açıklama yazılır;
    /// diğerleri (SQL hatası, eksik parametre) model sorguyu düzeltebilsin diye kalır ama kırpılır.
    /// </summary>
    private static string DescribeError(Exception ex)
    {
        if (ex is HttpRequestException or OperationCanceledException or System.Net.Sockets.SocketException)
            return UnreachableMessage;

        var message = ex.Message.Trim();
        return message.Length > MaxErrorLength ? message[..MaxErrorLength].TrimEnd() + "…" : message;
    }

    private async Task<string> RunProcAsync(Guid companyId, NebimRunProcRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await nebimClient.RunProcAsync(companyId, request, cancellationToken);
        }
        catch (AppException ex)
        {
            if (!await missingProcedureRecovery.TryInstallAsync(companyId, request.ProcName, ex.Message, cancellationToken))
                throw;
        }

        return await nebimClient.RunProcAsync(companyId, request, cancellationToken);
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
