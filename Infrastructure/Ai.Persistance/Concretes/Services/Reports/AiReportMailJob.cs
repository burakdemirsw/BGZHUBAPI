using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>
/// Zamanlanmış rapor maili işi (dbo.BackgroundJobs: AI_REPORT_MAIL, varsayılan dakikada bir). Gönderim zamanı gelen
/// raporları (dbo.AiReportSchedules) hazırlayıp alıcılarına yollar.
/// </summary>
internal sealed class AiReportMailJob(AiReportScheduleSender scheduleSender) : IScheduledJob
{
    private const int IntervalSeconds = 60;

    // Uzun listede tek rapor 1-2 dakika sürebilir; bir çalışma kilit süresine sığmalıdır.
    private const int MaxReportsPerRun = 10;
    private const int LockTimeoutSeconds = 30 * 60;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.AiReportMail,
        "Rapor maili (AI Sohbet)",
        "Zamanlanmış özel raporları hazırlar ve alıcılarına mail ile gönderir (dbo.AiReportSchedules, gönderim kaydı dbo.AiReportDeliveries).",
        IsEnabled: true,
        IntervalSeconds,
        MaxParallelism: null,
        LockTimeoutSeconds,
        Settings: []);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        => await scheduleSender.SendDueAsync(MaxReportsPerRun, cancellationToken);
}
