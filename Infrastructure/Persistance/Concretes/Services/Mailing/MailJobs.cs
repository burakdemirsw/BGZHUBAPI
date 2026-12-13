#nullable enable

using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.DTOs.Mailing;
using Application.Services;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services.Mailing
{
    /// <summary>Mail gönderimi (dbo.BackgroundJobs: MAIL_DISPATCH). Yalnız kuyruğa yazılmış mailleri gönderir.</summary>
    internal sealed class MailDispatchJob(
        MailQueueProcessor processor, IBackgroundJobService backgroundJobService, IOptions<MailingOptions> options) : IScheduledJob
    {
        private const int LockSeconds = 30 * 60;
        private readonly MailingOptions _defaults = options.Value;

        public BackgroundJobDefinition Definition => new(
            BackgroundJobCodes.MailDispatch,
            "Müşteri mailleri gönderimi",
            "Müşteri Mailleri ekranından gönderilen toplu mailleri ve abonelik, ödeme, AI kredisi maillerini sırayla gönderir. Kapalıyken mailler bekler.",
            _defaults.Enabled,
            _defaults.PollSeconds,
            null,
            LockSeconds,
            [
                BackgroundJobSettingSeed.Int(nameof(MailingOptions.BatchSize), "Tur başına mail",
                    "Bir çalışmada gönderilen en fazla mail.", _defaults.BatchSize, 1, 50),
                BackgroundJobSettingSeed.Int(nameof(MailingOptions.DailyLimit), "Günlük sınır",
                    "Son 24 saatte bu kadar mail gittiyse toplu mailler bekler; abonelik ve ödeme mailleri beklemez. Mail sağlayıcınızın günlük sınırının altında tutun.",
                    _defaults.DailyLimit, 1, 100_000)
            ]);

        public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        {
            var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.MailDispatch, _defaults, cancellationToken);
            await processor.StartDueCampaignsAsync(cancellationToken);
            return await processor.SendPendingAsync(settings.BatchSize, settings.DailyLimit, cancellationToken);
        }
    }

    /// <summary>Abonelik hatırlatmaları (dbo.BackgroundJobs: SUBSCRIPTION_MAIL).</summary>
    internal sealed class SubscriptionMailJob(
        ISubscriptionMailer mailer, IBackgroundJobService backgroundJobService, IOptions<SubscriptionMailOptions> options) : IScheduledJob
    {
        private const int LockSeconds = 10 * 60;
        private const int MaxReminderDay = 60;
        private readonly SubscriptionMailOptions _defaults = options.Value;

        public BackgroundJobDefinition Definition => new(
            BackgroundJobCodes.SubscriptionMail,
            "Abonelik hatırlatma mailleri",
            "Denemesi başlayan, süresi bitmek üzere olan ve süresi dolan şirketlerin yöneticilerine birer kez mail yazar. Açınca müşterilere mail gitmeye başlar.",
            _defaults.Enabled,
            _defaults.PollSeconds,
            null,
            LockSeconds,
            [
                new BackgroundJobSettingSeed(nameof(SubscriptionMailOptions.ReminderDays), "Hatırlatma günleri",
                    "Bitişe kaç gün kala mail gideceği, virgülle (örn. 7,1).", BackgroundJobSettingDataTypes.String, _defaults.ReminderDays)
            ]);

        public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        {
            var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.SubscriptionMail, _defaults, cancellationToken);
            var days = settings.ReminderDays
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(value => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var day) ? day : 0)
                .Where(day => day is > 0 and <= MaxReminderDay)
                .Distinct()
                .ToList();
            return await mailer.SendRemindersAsync(days, cancellationToken);
        }
    }
}
