using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>
/// E-ticaret sitesinden gelen sipariş bildirimleri (webhook). Bildirimi eklenti katmanı doğrular ve verir; burada
/// E-Ticaret SMS'in kaydına yazılıp kuyruğa alınır, SMS kuyruktan işlenir, böylece site uzun beklemez.
/// </summary>
public interface IOrderSmsWebhookService
{
    /// <summary>
    /// Bildirimi E-Ticaret SMS'e alır. Şirketin seçili sitesi bu bağlantı değilse ya da bildirimde sipariş numarası / durum
    /// yoksa kaydetmeden reddeder (yeni sipariş bildiriminde durum zorunlu değildir, işlenirken siteden okunur); uygulama kapalıysa "atlandı" olarak kaydeder; aksi hâlde kaydedip kuyruğa alır.
    /// </summary>
    Task<OrderSmsWebhookAckResponse> AcceptAsync(OrderSmsWebhookNotice notice, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kaydedilmiş bildirimi işler: siparişi siteden okur ve bildirimdeki durumun açık metni varsa SMS gönderir.
    /// </summary>
    Task ProcessAsync(Guid eventId, CancellationToken cancellationToken = default);
}
