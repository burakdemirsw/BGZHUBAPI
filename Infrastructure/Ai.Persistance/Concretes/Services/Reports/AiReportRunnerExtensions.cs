using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Kullanıcının başlattığı çalıştırmalar: uygulanamayan tarif, kullanıcıya gösterilecek hataya çevrilir.</summary>
internal static class AiReportRunnerExtensions
{
    internal static Task<AiReportRun> RunSavedAsync(this IAiReportRunner runner, AiReport report, AiReportRunOptions options, CancellationToken cancellationToken)
        => runner.RunForUserAsync(report.CompanyId, AiReportAccess.ReadDefinition(report), options, cancellationToken);

    internal static async Task<AiReportRun> RunForUserAsync(this IAiReportRunner runner, Guid companyId, AiReportDefinition definition, AiReportRunOptions options, CancellationToken cancellationToken)
    {
        try
        {
            return await runner.RunAsync(companyId, definition, options, cancellationToken);
        }
        catch (ReportDefinitionException ex)
        {
            throw AppErrors.AiReportInvalidRequest(ex.Message);
        }
    }
}
