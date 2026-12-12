using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// Kullanıcının kaydettirdiği Nebim özel sorguları (dbo.NebimCustomQueries): sohbette kaydetme ve adıyla çalıştırma, ekranda
/// listeleme, kapatma ve silme. Sorgunun metni yalnız burada durur, müşterinin Nebim veritabanına yazılmaz.
/// </summary>
public interface INebimCustomQueryService
{
    /// <summary>
    /// Sorguyu denetleyip kaydeder ya da günceller. Geçersiz sorgu, kullanılan ad ve aynı bilgileri gösteren başka bir kayıt
    /// hata fırlatmaz; neden, sonuçla döner ve kayıt yapılmaz.
    /// </summary>
    Task<NebimCustomQuerySaveResult> SaveAsync(Guid companyId, Guid? userId, SaveNebimCustomQueryRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kayıt döndüren kayıtlı sorgunun son çalışma zamanını yazar; diğer araçlarda bir şey yapmaz. Hata sohbeti bozmasın diye
    /// fırlatılmaz, loglanır.
    /// </summary>
    Task RecordRunAsync(Guid companyId, NebimToolExecutionResponse execution, CancellationToken cancellationToken = default);

    /// <summary>
    /// Çalıştırılan özel sorgunun sohbette görünen adı: kayıtlı sorguda açıklamasının ilk cümlesi, kaydedilmemişte AI'ın
    /// verdiği başlık. Diğer araçlarda ve adı bulunamayan sorguda <c>null</c>. Hata fırlatılmaz, loglanır.
    /// </summary>
    Task<string?> GetDisplayNameAsync(Guid companyId, NebimToolExecutionResponse execution, CancellationToken cancellationToken = default);

    /// <summary>Sohbete sunulan kayıtlı sorgular (açık olanlardan en son kullanılanlar), ada göre sıralı.</summary>
    Task<NebimCustomQueryCatalog> GetCatalogAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Çalıştırılmak istenen sorgu ekrandan kapatılmış mı.</summary>
    /// <param name="argumentsJson"><c>run_custom_query</c> aracının argümanları.</param>
    Task<bool> IsClosedAsync(Guid companyId, string argumentsJson, CancellationToken cancellationToken = default);

    /// <summary>Şirketin bu addaki sorgusu, metniyle (kapatılmış olsa da); yoksa <c>null</c>.</summary>
    Task<NebimCustomQueryText?> FindTextAsync(Guid companyId, string? name, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcının şirketindeki sorgular, en yeni önce.</summary>
    Task<List<NebimCustomQueryResponse>> GetListAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<NebimCustomQuerySqlResponse> GetSqlAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>Sorguyu sohbette kullanıma açar / kapatır.</summary>
    Task SetActiveAsync(Guid userId, Guid id, bool isActive, CancellationToken cancellationToken = default);

    /// <summary>Sorguyu siler. Kayıtlı bir özel raporun okuduğu sorgu silinmez.</summary>
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}
