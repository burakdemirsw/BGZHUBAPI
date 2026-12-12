using System;

namespace OrderSms.Application.Services;

/// <summary>
/// Kaydedilen bildirimlerin işlenme kuyruğu (bellekte). Kuyruk dolarsa ya da uygulama yeniden başlarsa kaçan bildirim
/// kayıtta bekler ve arka plan işi tarafından işlenir.
/// </summary>
public interface IOrderSmsWebhookQueue
{
    /// <summary>Bildirimi işlenmek üzere kuyruğa alır; beklemez.</summary>
    void Enqueue(Guid eventId);
}
