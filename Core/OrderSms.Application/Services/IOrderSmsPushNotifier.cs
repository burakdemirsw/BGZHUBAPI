using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>
/// E-Ticaret SMS'in telefon bildirimleri. Takip turu ve elle tarama çağırır; hata dışarı taşınmaz (yalnız loglanır), turu kesmez.
/// </summary>
public interface IOrderSmsPushNotifier
{
    /// <summary>E-ticaret sitesi okunamadı. Çağıran yalnız durum ilk kez başarısıza döndüğünde çağırır.</summary>
    Task NotifySourceFailedAsync(OrderSmsDispatchTarget target, string? errorMessage, CancellationToken cancellationToken = default);

    /// <summary>
    /// Turda kesin başarısız olan SMS'ler (deneme hakkı bitti ya da SMS ayarı eksik) için toplu bildirim. Turda yoksa bir
    /// şey yapmaz; sorun sürerse bildirim şirketin seçtiği aralıktan (saat) sık gitmez.
    /// </summary>
    /// <param name="target">Turun şirketi ve e-ticaret sitesi.</param>
    /// <param name="runStartedAt">Turun başladığı an (UTC); bundan sonra denenen kayıtlar bu turundur.</param>
    /// <param name="maxTryCount">Bir SMS'in en fazla deneme sayısı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task NotifySendFailuresAsync(OrderSmsDispatchTarget target, DateTime runStartedAt, int maxTryCount, CancellationToken cancellationToken = default);
}
