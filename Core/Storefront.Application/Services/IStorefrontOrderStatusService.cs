using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbette sipariş durumu: ziyaretçi cep telefonunu SMS koduyla doğrular, yalnız o numaraya ait siparişler gösterilir.
/// Sepet gerektirmez; sohbetten sipariş alınmayan platformda da çalışır. Mağaza açtıysa ziyaretçi siparişini karttan iptal
/// edebilir (<see cref="IStorefrontOrderCancelService"/>).
/// </summary>
public interface IStorefrontOrderStatusService
{
    /// <summary>Mağaza bu özelliği açmış ve SMS terminalini seçmiş mi.</summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>İşlem bu servisin kart düğmelerinden biri mi.</summary>
    bool CanHandle(string action);

    /// <summary>
    /// Asistanın aracı. Telefon bu oturumda doğrulandıysa siparişleri, doğrulanmadıysa doğrulama kartını döner; SMS göndermez
    /// (kodu ziyaretçi karttaki düğmeyle ister). isCancel: ziyaretçi siparişini iptal etmek istiyor; kartın yazısı buna göredir,
    /// iptal yine karttaki düğmeyle yapılır.
    /// </summary>
    Task<StorefrontOrderStatusLookup> LookupAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? orderNumber, bool isCancel, CancellationToken cancellationToken = default);

    /// <summary>Kart düğmeleri: kod iste, kodu yeniden gönder, kodu doğrula, siparişi iptal et.</summary>
    Task<StorefrontActionResult> HandleAsync(
        string action, StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request,
        StorefrontClientContext client, CancellationToken cancellationToken = default);
}
