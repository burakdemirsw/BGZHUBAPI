using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;

namespace Ai.Application.Services;

/// <summary>
/// Özel raporun mail ile gönderilmesi: elle ve zamanlanmış. Raporu gören herkes gönderebilir; zamanlamayı yalnız raporu
/// yazan kurar.
/// </summary>
public interface IAiReportMailService
{
    /// <summary>Alıcı olarak önerilen şirket kullanıcıları.</summary>
    Task<List<AiReportRecipientResponse>> GetRecipientsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<AiReportDeliveryResponse> SendAsync(Guid userId, Guid reportId, SendAiReportRequest request, CancellationToken cancellationToken = default);

    /// <summary>Raporun son gönderimleri, yeniden eskiye.</summary>
    Task<List<AiReportDeliveryResponse>> GetDeliveriesAsync(Guid userId, Guid reportId, CancellationToken cancellationToken = default);

    /// <summary>Rapora mail zamanlaması ekler; <c>ScheduleId</c> verilirse o zamanlamayı değiştirir.</summary>
    Task<AiReportScheduleResponse> SaveScheduleAsync(Guid userId, Guid reportId, SaveAiReportScheduleRequest request, CancellationToken cancellationToken = default);

    Task DeleteScheduleAsync(Guid userId, Guid reportId, Guid scheduleId, CancellationToken cancellationToken = default);
}
