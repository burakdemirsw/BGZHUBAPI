using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>Şirketin sipariş SMS gönderim kayıtları (salt okuma).</summary>
public interface IOrderSmsMessageService
{
    /// <summary>Filtreli sayfa; en yeni kayıt önce.</summary>
    Task<PagedResult<OrderSmsMessageResponse>> GetPagedAsync(Guid userId, OrderSmsMessagePagedRequest request, CancellationToken cancellationToken = default);
}
