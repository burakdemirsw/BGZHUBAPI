using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>Şirketin E-Ticaret SMS gönderim raporu (salt okuma).</summary>
public interface IOrderSmsReportService
{
    /// <summary>Aralıktaki gönderimlerin toplamları, günlük dağılımı, sipariş durumu / SMS terminali kırılımı ve hata nedenleri.</summary>
    Task<OrderSmsReportResponse> GetAsync(Guid userId, OrderSmsReportRequest request, CancellationToken cancellationToken = default);
}
