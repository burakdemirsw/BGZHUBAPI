using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Repositories;

public interface INebimCustomQueryExecutionLogRepository : IRepository<NebimCustomQueryExecutionLog>
{
    /// <summary>
    /// Planner prompt'una few-shot örnek olarak eklenecek, başarıyla çalışmış custom query kayıtlarını getirir.
    /// Aynı soru tekrar sorulduğunda modelin doğrulanmış planı taklit etmesini sağlar.
    /// </summary>
    /// <param name="take">Getirilecek en fazla kayıt sayısı.</param>
    Task<IReadOnlyList<NebimCustomQueryExecutionLog>> GetSuccessfulExamplesAsync(
        Guid companyId,
        int take,
        CancellationToken cancellationToken = default);
}
