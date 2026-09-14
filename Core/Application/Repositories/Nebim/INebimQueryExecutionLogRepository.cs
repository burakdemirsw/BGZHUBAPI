using Domain.Entities;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Repositories;

public interface INebimQueryExecutionLogRepository : IRepository<NebimQueryExecutionLog>
{
    /// <summary>
    /// Yerel planner eğitimi için başarılı Nebim query execution log kayıtlarını NebimQuery ilişkisiyle getirir.
    /// </summary>
    Task<IReadOnlyList<NebimQueryExecutionLog>> GetSuccessfulForTrainingAsync(
        Guid companyId,
        int take,
        CancellationToken cancellationToken = default);
}
