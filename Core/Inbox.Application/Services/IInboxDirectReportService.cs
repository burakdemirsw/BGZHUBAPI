using System;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;

namespace Inbox.Application.Services;

/// <summary>
/// Sosyal Medya AI Asistanı'nın raporu: Sohbetler'deki doğrudan mesajlardan (Instagram, WhatsApp) sayılır. Şirket oturumdaki
/// kullanıcıdan çözülür; kullanıcı yalnız Sohbetler'de görebildiği sosyal medya hesaplarını görür (INBOX_019).
/// </summary>
public interface IInboxDirectReportService
{
    Task<InboxDirectReportResponse> GetReportAsync(Guid userId, InboxDirectReportRequest request, CancellationToken cancellationToken = default);
}
