using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Payment;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: sohbette sunulan ödeme yöntemlerinin açık / kapalı durumu ve e-ticaret platformundaki kodları. Eşleme
/// widget'ın bağlı olduğu eklenti içindir; şirket her zaman kullanıcıdan çözülür.
/// </summary>
public interface IStorefrontPaymentSettingsService
{
    /// <summary>Aktif ödeme yöntemleri ve şirketin eşlemeleri (sıra numarasına göre).</summary>
    Task<IReadOnlyList<StorefrontPaymentMappingResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Eşlemeleri kaydeder; en az bir yöntem açık kalmalıdır.</summary>
    Task<IReadOnlyList<StorefrontPaymentMappingResponse>> SaveAsync(Guid userId, SaveStorefrontPaymentMappingsRequest request, CancellationToken cancellationToken = default);
}
