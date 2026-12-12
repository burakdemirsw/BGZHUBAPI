using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// AI'ın yazdığı Nebim özel sorgularının kaydı (dbo.NebimCustomQueries): sohbette kaydetme ve yeniden kullanma, ekranda
/// listeleme ve kapatma.
/// </summary>
public interface INebimCustomQueryService
{
    /// <summary>
    /// Sohbette çalışan özel sorgu aracının sonucunu kayda geçirir: kaydedilen sorgu eklenir / güncellenir, kayıt döndüren
    /// sorgunun son çalışma zamanı yazılır. Diğer araçlarda bir şey yapmaz. Hata sohbeti bozmasın diye fırlatılmaz, loglanır.
    /// </summary>
    Task RecordAsync(Guid companyId, Guid? userId, NebimToolExecutionResponse execution, CancellationToken cancellationToken = default);

    /// <summary>Sohbette cevap getirmiş ve açık olan sorgular (en son kullanılanlar), ada göre sıralı.</summary>
    Task<NebimCustomQueryCatalog> GetCatalogAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Çalıştırılmak istenen sorgu ekrandan kapatılmış mı.</summary>
    /// <param name="argumentsJson"><c>run_custom_query</c> aracının argümanları.</param>
    Task<bool> IsClosedAsync(Guid companyId, string argumentsJson, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcının şirketindeki sorgular, en yeni önce.</summary>
    Task<List<NebimCustomQueryResponse>> GetListAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<NebimCustomQuerySqlResponse> GetSqlAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>Sorguyu sohbette kullanıma açar / kapatır.</summary>
    Task SetActiveAsync(Guid userId, Guid id, bool isActive, CancellationToken cancellationToken = default);
}
