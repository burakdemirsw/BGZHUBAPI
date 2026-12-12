using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>
/// E-ticaret sitesinden gelen sipariş durumu bildirimleri (webhook). Bildirim doğrulanıp kaydedilir ve kuyruğa alınır;
/// SMS kuyruktan işlenir, böylece site uzun beklemez.
/// </summary>
public interface IOrderSmsWebhookService
{
    /// <summary>
    /// Ticimax bildirimini kullanıcı adı ve şifreyle doğrular, kaydeder ve işlenmek üzere kuyruğa alır. Kullanıcı adı ya
    /// da şifre hatalıysa yetkisiz, sipariş numarası ya da durumu yoksa geçersiz istek hatası fırlatır.
    /// </summary>
    Task<OrderSmsWebhookAckResponse> ReceiveTicimaxAsync(TicimaxOrderWebhookRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kaydedilmiş bildirimi işler: siparişi siteden okur ve bildirimdeki durumun açık metni varsa SMS gönderir. Arka plan
    /// servisi kapalıysa bildirim bekler (servis açılınca geriye bakma süresi içindekiler işlenir).
    /// </summary>
    Task ProcessAsync(Guid eventId, CancellationToken cancellationToken = default);
}
