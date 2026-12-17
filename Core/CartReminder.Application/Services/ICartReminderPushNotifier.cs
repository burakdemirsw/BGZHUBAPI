using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Services;

/// <summary>Sepet Hatırlatma'nın telefon bildirimleri. Hata dışarı taşınmaz (yalnız loglanır), turu kesmez.</summary>
public interface ICartReminderPushNotifier
{
    /// <summary>Hatırlatmalar gitmiyor. Sorun sürerse bildirim şirketin seçtiği aralıktan (saat) sık gitmez.</summary>
    /// <param name="reason">Müşteriye gösterilecek neden.</param>
    Task NotifyFailedAsync(CartReminderTarget target, string reason, CancellationToken cancellationToken = default);
}
