using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Sms;

namespace Storefront.Application.Services;

/// <summary>Panel: asistanın gönderdiği SMS'lerin raporu (salt okunur). Şirket kullanıcıdan çözülür.</summary>
public interface IStorefrontSmsReportService
{
    Task<StorefrontSmsReportResponse> GetReportAsync(Guid userId, StorefrontSmsReportRequest request, CancellationToken cancellationToken = default);

    Task<StorefrontSmsListResponse> GetListAsync(Guid userId, StorefrontSmsListRequest request, CancellationToken cancellationToken = default);
}
