using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>Şirketin seçili e-ticaret sitesinde sipariş durumu bazında SMS metinleri.</summary>
public interface IOrderSmsTemplateService
{
    /// <summary>Seçili sitenin bütün aktif durumları şirketin metniyle (yoksa önerilen metinle) ve yer tutucu listesiyle.</summary>
    Task<OrderSmsTemplatesResponse> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Seçili sitedeki bir durumun metnini ekler ya da günceller.</summary>
    Task<OrderSmsTemplateResponse> SaveAsync(Guid userId, SaveOrderSmsTemplateRequest request, CancellationToken cancellationToken = default);

    /// <summary>Seçili sitedeki durumların metinlerini tek seferde kaydeder; güncel listeyi döner.</summary>
    Task<OrderSmsTemplatesResponse> SaveAllAsync(Guid userId, SaveAllOrderSmsTemplatesRequest request, CancellationToken cancellationToken = default);
}
