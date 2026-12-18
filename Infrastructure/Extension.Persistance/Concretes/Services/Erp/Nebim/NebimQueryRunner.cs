using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>
/// AI'ın yazdığı sorguyu Nebim'deki sabit prosedürle çalıştırır. Sorgu metin olarak gönderilir, denetimi prosedür yapar ve
/// müşterinin veritabanında nesne bırakmaz (nebim-sql/procedures/ozel-sorgu/ai_run_query.sql).
/// </summary>
public sealed class NebimQueryRunner(NebimProcedureRunner procedureRunner)
{
    internal const string ProcedureName = "ai_run_query";

    /// <summary>
    /// AI'ın yazdığı sorgu müşterinin canlı Nebim'inde çalışır: ağır bir sorgu ERP'yi yormasın diye beklenen en uzun süre
    /// (hazır araçlarda 5 dakika). SQL Server yolunda sorgu sunucuda durdurulur; Integrator yolunda yalnız beklemekten vazgeçilir.
    /// </summary>
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(60);

    private const string TimeoutMessage =
        "Sorgu 60 saniyede tamamlanmadı ve durduruldu. Tarih aralığını daralt, gereksiz tablo birleştirmelerini çıkar ya da " +
        "toplamı (GROUP BY) Nebim'de hesaplayan daha hafif bir sorgu yaz.";

    /// <param name="Parameters">Parametreler ve değerleri (JSON nesnesi).</param>
    /// <param name="OrderBy">Sıralanan sonuç kolonları, virgülle; her birine DESC eklenebilir. Boşsa ilk kolon.</param>
    public sealed record Query(string SqlText, string? Parameters = null, string? OrderBy = null, string? Page = null, string? PageSize = null);

    /// <param name="Error">Sorgunun neden geçersiz olduğu; geçerliyse <c>null</c>.</param>
    /// <param name="ResultColumns">Virgülle ayrılmış kolon adları.</param>
    public sealed record CheckResult(string? Error, string? ResultColumns);

    public Task<NebimToolExecutionResponse> RunAsync(Guid companyId, string toolName, Query query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return ExecuteAsync(companyId, toolName, query, checkOnly: false, cancellationToken);
    }

    /// <summary>Sorguyu çalıştırmadan denetler.</summary>
    public async Task<CheckResult> CheckAsync(Guid companyId, string toolName, string sqlText, IEnumerable<string> parameterNames, string? orderBy, CancellationToken cancellationToken = default)
    {
        var parameters = new JsonObject(parameterNames.Select(name => KeyValuePair.Create(name, (JsonNode?)null)));
        var result = await ExecuteAsync(companyId, toolName, new Query(sqlText, parameters.ToJsonString(), orderBy), checkOnly: true, cancellationToken);

        return result.Success
            ? new CheckResult(null, NebimCustomQueryReader.ReadText(NebimCustomQueryReader.ReadFirstRow(result.ResponseJson), "ResultColumns"))
            : new CheckResult(result.Error ?? "Sorgu denetlenemedi.", null);
    }

    private async Task<NebimToolExecutionResponse> ExecuteAsync(Guid companyId, string toolName, Query query, bool checkOnly, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(QueryTimeout);

        var result = await procedureRunner.RunAsync(
            companyId,
            toolName,
            toolName,
            () => new NebimRunProcRequest(ProcedureName,
            [
                new NebimProcParameter("SqlText", query.SqlText),
                new NebimProcParameter("Parameters", query.Parameters ?? string.Empty),
                new NebimProcParameter("OrderBy", query.OrderBy ?? string.Empty),
                new NebimProcParameter("Page", query.Page ?? string.Empty),
                new NebimProcParameter("PageSize", query.PageSize ?? string.Empty),
                new NebimProcParameter("CheckOnly", checkOnly ? "1" : string.Empty)
            ]),
            timeout.Token);

        // Kullanıcı soruyu durdurduysa iptal olduğu gibi kalır; yalnız süre dolduysa açıklama değişir
        return !result.Success && timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested
            ? result with { Error = TimeoutMessage }
            : result;
    }
}
