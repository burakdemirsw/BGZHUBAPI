using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using CartReminder.Application.DTOs;
using CartReminder.Application.Services;

namespace CartReminder.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// Sepet hatırlatmanın zamanlanmış işi (dbo.BackgroundJobs: CART_REMINDER_DISPATCH). Kime, ne zaman gideceği şirketin ayarıdır;
/// buradaki ayarlar bütün şirketler için denemelerin sınırlarıdır.
/// </summary>
public sealed class CartReminderDispatchJob(
    ICartReminderDispatchService dispatchService,
    IBackgroundJobService backgroundJobService) : IScheduledJob
{
    private static readonly CartReminderJobOptions Defaults = new();

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.CartReminderDispatch,
        "Sepet hatırlatmalarının gönderimi",
        "E-ticaret sitesinde ödemesi bulunmayan siparişleri okur, bekleme süresi dolan müşterilere bir kez SMS gönderir; ayarda açıksa hediye çeki de açar (kayıt: dbo.CartReminderMessages).",
        IsEnabled: true,
        IntervalSeconds: 300,
        MaxParallelism: null,
        LockTimeoutSeconds: 1800,
        [
            BackgroundJobSettingSeed.Int(nameof(CartReminderJobOptions.MaxTryCount), "En fazla deneme", "SMS firmasının reddettiği SMS en fazla bu kadar denenir.", Defaults.MaxTryCount, 1, 10),
            BackgroundJobSettingSeed.Int(nameof(CartReminderJobOptions.RetryDelayMinutes), "Yeniden deneme aralığı (dk)", "Reddedilen SMS yeniden denenmeden önce beklenen süre.", Defaults.RetryDelayMinutes, 1, 1440),
            BackgroundJobSettingSeed.Int(nameof(CartReminderJobOptions.CatchUpHours), "Geriye dönük süre (saat)", "Servis bir süre çalışmadıysa, zamanı bu kadar saatten çok geçmiş siparişlere hatırlatma gönderilmez.", Defaults.CatchUpHours, 1, 48),
            BackgroundJobSettingSeed.Int(nameof(CartReminderJobOptions.MaxMessagesPerRun), "Turda en fazla SMS", "Bir turda bir şirkete gönderilecek en fazla SMS; kalanı sonraki tura kalır.", Defaults.MaxMessagesPerRun, 1, 1000)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var options = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.CartReminderDispatch, Defaults, cancellationToken);
        return await dispatchService.RunAsync(options, cancellationToken);
    }
}
