using Application.Repositories;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class NebimQueryExecutionLogRepository : Repository<NebimQueryExecutionLog>, INebimQueryExecutionLogRepository
{
    public NebimQueryExecutionLogRepository(AIMessageDbContext context) : base(context)
    {
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NebimQueryExecutionLog>> GetSuccessfulForTrainingAsync(
        Guid companyId,
        int take,
        CancellationToken cancellationToken = default)
    {
        if (take <= 0)
            return [];

        return await GetWhere(
                x => x.CompanyId == companyId
                     && x.IsSuccess
                     && x.RowCount > 0,
                tracking: false)
            .OrderByDescending(x => x.CreatedDate)
            .Take(take)
            .Select(x => new NebimQueryExecutionLog
            {
                Id = x.Id,
                CompanyId = x.CompanyId,
                ConversationId = x.ConversationId,
                NebimQueryId = x.NebimQueryId,
                ToolName = x.ToolName,
                QueryKey = x.QueryKey,
                RouteType = x.RouteType,
                RequestJson = x.RequestJson,
                RowCount = x.RowCount,
                IsSuccess = x.IsSuccess,
                CreatedDate = x.CreatedDate,
                NebimQuery = new NebimQuery
                {
                    Id = x.NebimQuery.Id,
                    ToolName = x.NebimQuery.ToolName,
                    QueryKey = x.NebimQuery.QueryKey,
                    ToolDescription = x.NebimQuery.ToolDescription,
                    QueryText = x.NebimQuery.QueryText,
                    RouteType = x.NebimQuery.RouteType,
                    SchemaJson = x.NebimQuery.SchemaJson
                }
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
