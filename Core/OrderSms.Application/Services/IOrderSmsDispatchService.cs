using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>
/// Gönderim akışının bildirim (webhook) dışındaki işlemleri: takip turu, elle tarama, yeniden gönderme ve deneme SMS'i.
/// Aynı sipariş + durum için SMS bir kez açılır.
/// </summary>
public interface IOrderSmsDispatchService
{
    /// <summary>
    /// Takip turu (bildirim tüketicisi belirli aralıkla çağırır): uygulaması açık şirketlerde kuyruğun kaçırdığı ve
    /// başarısız bildirimleri işler, başarısız SMS'leri yeniden dener, takip numarası bekleyenlere bakar. Sipariş
    /// taraması yapmaz.
    /// </summary>
    Task RunFollowUpsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Panelden elle tarama (uygulama kapalı olsa da çalışır; site ve SMS terminali seçili olmalıdır). Sipariş numarası
    /// verilirse yalnız o sipariş değerlendirilir.
    /// </summary>
    Task<OrderSmsRunResult> RunNowAsync(Guid userId, RunOrderSmsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Gönderilmemiş kaydı şimdi yeniden gönderir.</summary>
    Task<OrderSmsMessageResponse> RetryAsync(Guid userId, Guid messageId, CancellationToken cancellationToken = default);

    /// <summary>Seçili SMS terminaliyle deneme SMS'i gönderir (gönderim kaydına yazılmaz).</summary>
    Task<OrderSmsTestResponse> SendTestAsync(Guid userId, SendOrderSmsTestRequest request, CancellationToken cancellationToken = default);
}
