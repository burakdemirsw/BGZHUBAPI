using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Domain.Entities;
using Application.DTOs.PushNotification;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>
/// Rapor mailinin telefon bildirimleri: raporu alan şirket kullanıcısına "size rapor geldi", zamanlamayı kuran kullanıcıya
/// "gönderildi" ya da "gönderilemedi". Bildirimde yalnız raporun adı ve kişiler yazar; rakamlar kilit ekranında görünmez.
/// Hata dışarı taşınmaz (yalnız loglanır): mail gitmişse bildirim yüzünden başarısız sayılmaz.
/// </summary>
internal sealed class AiReportPushNotifier(
    IPushNotificationPublisher publisher,
    IUserRepository userRepository,
    ILogger<AiReportPushNotifier> logger)
{
    private const string ListUrl = "/ai-chat/saved-reports";

    private sealed record Recipient(Guid Id, string Name, string Email);

    /// <param name="delivered">Mailin ulaştığı adresler.</param>
    /// <param name="failed">Mailin ulaşmadığı adresler.</param>
    internal Task NotifyDeliveryAsync(AiReport report, User sender, IReadOnlyList<string> delivered, IReadOnlyList<string> failed, bool isScheduled, CancellationToken cancellationToken)
        => TryAsync(report, async () =>
        {
            var users = await FindUsersAsync(report.CompanyId, delivered.Concat(failed), cancellationToken);

            // Kendine gönderen kullanıcı tek bildirim alır: zamanlanmışsa sonucu, elle gönderdiyse hiçbirini.
            var receivers = users.Where(user => user.Id != sender.Id && delivered.Contains(user.Email, StringComparer.OrdinalIgnoreCase)).Select(user => user.Id).ToList();
            if (receivers.Count > 0)
                await PublishAsync(report, AiChatPushTypes.ReportReceived, $"{AiReportMapper.FullName(sender)} size rapor gönderdi", $"{report.Name} · mail kutunuzda", receivers, canOpen: report.IsShared, cancellationToken);

            // Elle gönderen sonucu ekranda görür.
            if (!isScheduled)
                return;

            if (delivered.Count > 0)
                await PublishAsync(report, AiChatPushTypes.ReportSent, "Raporunuz gönderildi", $"{report.Name} · {DescribeRecipients(delivered, users)}", [sender.Id], canOpen: true, cancellationToken);
            if (failed.Count > 0)
                await PublishFailureAsync(report, sender.Id, $"Ulaşmayan: {DescribeRecipients(failed, users)}", cancellationToken);
        });

    /// <summary>Zamanlanmış rapor hazırlanamadı ya da gönderilemedi.</summary>
    internal Task NotifyFailureAsync(AiReport report, Guid ownerId, string reason, CancellationToken cancellationToken)
        => TryAsync(report, () => PublishFailureAsync(report, ownerId, reason, cancellationToken));

    private Task PublishFailureAsync(AiReport report, Guid ownerId, string reason, CancellationToken cancellationToken)
        => PublishAsync(report, AiChatPushTypes.ReportFailed, "Raporunuz gönderilemedi", $"{report.Name} · {reason}", [ownerId], canOpen: true, cancellationToken);

    // Etiket verilmez: aynı raporun sonraki gönderimi öncekinin bildirimini silmez.
    private Task PublishAsync(AiReport report, string typeCode, string title, string body, List<Guid> userIds, bool canOpen, CancellationToken cancellationToken)
        => publisher.PublishAsync(
            new PushNotificationMessage(
                report.CompanyId,
                typeCode,
                title,
                body,
                canOpen ? $"{ListUrl}/{report.Id}" : ListUrl,
                Tag: null,
                ReferenceKeys: [report.Id.ToString()],
                RecipientUserIds: userIds),
            cancellationToken);

    private async Task<List<Recipient>> FindUsersAsync(Guid companyId, IEnumerable<string> addresses, CancellationToken cancellationToken)
    {
        var emails = addresses.ToList();
        var users = await userRepository
            .GetWhere(user => user.CompanyId == companyId && !user.IsBlocked && emails.Contains(user.Email), tracking: false)
            .ToListAsync(cancellationToken);

        return users.ConvertAll(user => new Recipient(user.Id, AiReportMapper.FullName(user), user.Email));
    }

    /// <summary>"Ayşe Can" ya da "Ayşe Can ve 2 kişi daha"; şirket kullanıcısı olmayanın adresi yazılır.</summary>
    private static string DescribeRecipients(IReadOnlyList<string> addresses, List<Recipient> users)
    {
        var first = users.Find(user => user.Email.Equals(addresses[0], StringComparison.OrdinalIgnoreCase))?.Name ?? addresses[0];
        return addresses.Count == 1 ? first : $"{first} ve {addresses.Count - 1} kişi daha";
    }

    private async Task TryAsync(AiReport report, Func<Task> notify)
    {
        try
        {
            await notify();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Rapor bildirimi gönderilemedi. ReportId={ReportId}", report.Id);
        }
    }
}
