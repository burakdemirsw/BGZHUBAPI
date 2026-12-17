using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Customer;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: Web Sitesi AI Asistanı'nın sohbetten kaydettiği müşteriler (salt okunur). Şirket oturumdaki kullanıcıdan
/// çözülür; başka şirketin müşterisi bulunamadı (STOREFRONT_022) sayılır. Müşteriyi sohbette açan / güncelleyen servis
/// <see cref="IStorefrontCustomerService"/>'tir.
/// </summary>
public interface IStorefrontCustomerPanelService
{
    Task<StorefrontCustomerListResponse> GetListAsync(Guid userId, StorefrontCustomerListRequest request, CancellationToken cancellationToken = default);

    /// <summary>Müşterinin iletişim bilgileri, adresleri, siparişleri ve sohbetleri.</summary>
    Task<StorefrontCustomerDetailResponse> GetDetailAsync(Guid userId, StorefrontCustomerIdRequest request, CancellationToken cancellationToken = default);
}
