using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class NebimCustomQueryExecutionLogRepository : Repository<NebimCustomQueryExecutionLog>, INebimCustomQueryExecutionLogRepository
{
    public NebimCustomQueryExecutionLogRepository(AIMessageDbContext context) : base(context)
    {
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NebimCustomQueryExecutionLog>> GetSuccessfulExamplesAsync(
        Guid companyId,
        int take,
        CancellationToken cancellationToken = default)
    {
        if (take <= 0)
            return [];

        // Sonuc dondurmeyen planlar ornek olarak zararlidir; yalnizca satir ureten calismalar alinir.
        return await GetWhere(
                x => x.CompanyId == companyId
                     && x.IsSuccess
                     && x.RowCount > 0
                     && x.PlanJson != null
                     && x.RequestText != "",
                tracking: false)
            .OrderByDescending(x => x.CreatedDate)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

}
