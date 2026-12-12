using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>
/// Gönderim akışı: e-ticaret sitesinden durumu değişen siparişleri okur, şirketin o durum için açık metnini
/// doldurur ve SMS terminaliyle gönderir. Aynı sipariş + durum için SMS bir kez açılır.
/// </summary>
public interface IOrderSmsDispatchService
{
    /// <summary>Arka plan işi: uygulaması açık bütün şirketleri tarar, başarısız kayıtları yeniden dener.</summary>
    Task<IReadOnlyList<OrderSmsRunResult>> RunDueAsync(CancellationToken cancellationToken = default);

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
