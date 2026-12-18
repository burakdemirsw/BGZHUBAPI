#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Domain.Entities;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Kuyruktaki bildirim SMS'ini gönderir: uygulamanın seçili SMS terminaliyle, alıcılardan telefon numarası kayıtlı olanlara. Terminal
    /// seçilmemişse ya da şirkette kapalıysa, şirketin günlük sınırı dolduysa SMS gitmez (bildirim ve mail etkilenmez). Her deneme
    /// dbo.NotificationSmsDeliveries'e yazılır; lisansı biten uygulamada <see cref="ISmsSenderService"/> göndermez.
    /// </summary>
    public sealed class NotificationSmsDeliveryService(
        AIMessageDbContext context,
        NotificationSmsTerminalStore terminals,
        ISmsSenderService smsSender,
        IOptions<NotificationSmsOptions> options,
        ILogger<NotificationSmsDeliveryService> logger)
    {
        private const int ErrorMaxLength = 300;

        public async Task DeliverAsync(NotificationSmsJob job, CancellationToken cancellationToken)
        {
            var terminal = await terminals.FindSelectedAsync(job.CompanyId, job.AppCode, cancellationToken);
            if (terminal is null)
            {
                logger.LogInformation("Bildirim SMS'i gönderilmedi: uygulamanın SMS terminali seçili değil ya da kapalı. CompanyId={CompanyId} AppCode={AppCode}",
                    job.CompanyId, job.AppCode);
                return;
            }

            var userIds = job.UserIds.ToList();
            var users = await context.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.Id) && u.CompanyId == job.CompanyId && !u.IsBlocked && u.PhoneNumber != null && u.PhoneNumber != "")
                .Select(u => new { u.Id, u.PhoneNumber })
                .ToListAsync(cancellationToken);
            // Aynı numara iki kullanıcıda kayıtlıysa tek SMS gider
            var recipients = users.DistinctBy(u => PhoneKey(u.PhoneNumber!)).ToList();
            if (recipients.Count == 0)
                return;

            var since = DateTime.UtcNow.AddDays(-1);
            var sentToday = await context.NotificationSmsDeliveries
                .CountAsync(d => d.CompanyId == job.CompanyId && d.IsSent && d.CreatedDate > since, cancellationToken);
            var remaining = Math.Max(0, options.Value.DailyLimit - sentToday);
            if (recipients.Count > remaining)
            {
                logger.LogInformation("Şirketin günlük bildirim SMS'i sınırı doldu; {Skipped} SMS gönderilmedi. CompanyId={CompanyId}",
                    recipients.Count - remaining, job.CompanyId);
                recipients = recipients.Take(remaining).ToList();
            }

            var deliveries = new List<NotificationSmsDelivery>();
            foreach (var recipient in recipients)
            {
                var result = await smsSender.SendSmsAsync(job.CompanyId, job.AppCode, recipient.PhoneNumber!, job.Text, terminal.Code, cancellationToken);
                var now = DateTime.UtcNow;
                deliveries.Add(new NotificationSmsDelivery
                {
                    Id = Guid.NewGuid(),
                    CompanyId = job.CompanyId,
                    AppCode = job.AppCode,
                    TypeCode = job.TypeCode,
                    UserId = recipient.Id,
                    ProviderCode = terminal.Code,
                    IsSent = result.IsSuccess,
                    ErrorMessage = result.IsSuccess ? null : Shorten(result.ErrorMessage ?? result.ErrorCode ?? "SMS gönderilemedi."),
                    CreatedDate = now,
                    UpdatedDate = now
                });
            }

            if (deliveries.Count == 0)
                return;

            context.NotificationSmsDeliveries.AddRange(deliveries);
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <summary>Numaranın son 10 hanesi: "+90 532 …" ile "0532 …" aynı numara sayılır.</summary>
        private static string PhoneKey(string phoneNumber)
        {
            var digits = new string(phoneNumber.Where(char.IsDigit).ToArray());
            return digits.Length > 10 ? digits[^10..] : digits;
        }

        private static string Shorten(string text) => text.Length <= ErrorMaxLength ? text : text[..ErrorMaxLength];
    }
}
