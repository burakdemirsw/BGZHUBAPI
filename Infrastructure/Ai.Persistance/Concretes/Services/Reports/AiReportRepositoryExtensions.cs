using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.Reports;

internal static class AiReportRepositoryExtensions
{
    /// <summary>Son çalışma bilgisini yazar; raporun düzenlenme tarihi değişmez.</summary>
    internal static Task<int> RecordRunAsync(this IAiReportRepository repository, Guid reportId, int rowCount, CancellationToken cancellationToken)
        => repository
            .GetWhere(report => report.Id == reportId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(report => report.LastRunDate, DateTime.UtcNow)
                .SetProperty(report => report.LastRowCount, rowCount), cancellationToken);
}
