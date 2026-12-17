using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Services;

/// <summary>Hatırlatmaların gönderilmesi: zamanlanmış tur ve paneldeki elle gönderim.</summary>
public interface ICartReminderDispatchService
{
    /// <summary>
    /// Uygulaması açık ve lisansı süren bütün şirketlerde ödemesiz siparişleri tarar, zamanı gelen SMS'leri gönderir. Gönderilen SMS
    /// sayısı döner; bir şirketin hatası ötekileri durdurmaz.
    /// </summary>
    Task<int> RunAsync(CartReminderJobOptions options, CancellationToken cancellationToken = default);

    /// <summary>Sitede son 24 saatte verilmiş, ödemesi bulunmayan siparişler; SMS gönderilmez.</summary>
    Task<List<CartReminderUnpaidOrderResponse>> GetUnpaidOrdersAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş numarasıyla hatırlatma gönderir. Bekleme süresi, gönderim saati, tutar sınırı ve aynı müşteriye tekrar süresi
    /// uygulanmaz; ödeme ve SMS izni yine kontrol edilir. Siparişe SMS gittiyse hata verir.
    /// </summary>
    Task<CartReminderMessageResponse> SendOrderAsync(Guid userId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>Listedeki kaydı <see cref="SendOrderAsync"/> kurallarıyla şimdi gönderir.</summary>
    Task<CartReminderMessageResponse> SendMessageAsync(Guid userId, Guid messageId, CancellationToken cancellationToken = default);

    /// <summary>Örnek değerlerle deneme SMS'i; kayda yazılmaz, sitede çek açılmaz.</summary>
    Task<CartReminderTestResponse> SendTestAsync(Guid userId, SendCartReminderTestRequest request, CancellationToken cancellationToken = default);
}
