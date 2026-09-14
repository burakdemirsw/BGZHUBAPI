using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services.Nebim;

/// <summary>
/// Eğitim dataset'indeki MSG_ prosedür örneklerini sorgu anında aranabilir hale getirir.
/// Modelfile'a sadece birkaç örnek gömülebildiği için, kalan örnekler retrieval ile prompt'a taşınır.
/// </summary>
public interface INebimPlannerExampleStore
{
    /// <summary>
    /// Kullanıcı sorusuna ve aday tablolara en çok benzeyen prosedür örneklerini döndürür.
    /// </summary>
    /// <param name="companyId">Örneklerin ait olduğu şirket.</param>
    /// <param name="message">Kullanıcının doğal dildeki sorusu.</param>
    /// <param name="candidateTableNames">Planlayıcının seçtiği aday tablo adları; eşleşenler öne alınır.</param>
    /// <param name="maxResults">Döndürülecek en fazla örnek sayısı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NebimPlannerProcedureExample>> FindSimilarAsync(
        Guid companyId,
        string message,
        IReadOnlyCollection<string> candidateTableNames,
        int maxResults,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Dataset'ten okunan tek bir MSG_ prosedür örneği.
/// </summary>
/// <param name="ProcedureName">Prosedür adı.</param>
/// <param name="ProcedureSql">Prosedürün SQL gövdesi (kısaltılmış olabilir).</param>
public sealed record NebimPlannerProcedureExample(string ProcedureName, string ProcedureSql);
