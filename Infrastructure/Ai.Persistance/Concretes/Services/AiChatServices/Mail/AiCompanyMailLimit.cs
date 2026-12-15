#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Repositories;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Mail;

/// <summary>
/// Şirketin AI Sohbet'ten 24 saatte gönderebileceği mail sınırı. Rapor gönderimleri (elle ve zamanlanmış), cevap mailleri ve
/// AI'ya yazdırılan mailler birlikte sayılır.
/// </summary>
internal sealed class AiCompanyMailLimit(IAiReportDeliveryRepository deliveryRepository, IAiChatMailRepository chatMailRepository)
{
    internal const int DailyLimit = 200;

    /// <summary>Şirketin son 24 saatteki mailleriyle birlikte sınır aşılacaksa hata verir.</summary>
    /// <exception cref="AppException">Sınır doldu.</exception>
    internal async Task EnsureAsync(Guid companyId, int recipientCount, CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow.AddDays(-1);
        var reportMails = await deliveryRepository
            .GetWhere(delivery => delivery.CompanyId == companyId && delivery.CreatedDate >= since, tracking: false)
            .SumAsync(delivery => delivery.SentCount, cancellationToken);
        var chatMails = await chatMailRepository
            .GetWhere(mail => mail.CompanyId == companyId && mail.CreatedDate >= since, tracking: false)
            .SumAsync(mail => mail.SentCount, cancellationToken);

        if (reportMails + chatMails + recipientCount > DailyLimit)
            throw AppErrors.AiReportMailLimitReached(DailyLimit);
    }
}
