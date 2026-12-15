using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>İade formunun müşteriye açık kuralları ve talebin personel ekranındaki sonuç bilgileri.</summary>
    public interface IWmsReturnClaimResolutionService
    {
        /// <summary>İade formunda hangi işlemlerin sunulacağı ve hangi nedende fotoğraf isteneceği.</summary>
        Task<WmsReturnClaimOptionsResponse> GetOptionsAsync(
            Guid companyId,
            Guid extensionId,
            CancellationToken cancellationToken = default);

        /// <summary>Talebin fotoğrafları, değişim siparişi ve hediye çeki; kullanıcının şirkete erişimi denetlenir.</summary>
        Task<WmsReturnClaimResolutionResponse> GetAsync(
            Guid userId,
            WmsReturnClaimResolutionRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Onaylanmış ama değişim siparişi ya da hediye çeki açılmamış talepler, en eski karar başta. İade kurallarını
        /// kullanmayan şirkette ve kurallar ilk kaydedilmeden açılmış taleplerde boştur.
        /// </summary>
        Task<List<WmsReturnClaimPendingActionResponse>> GetPendingActionsAsync(
            Guid userId,
            WmsReturnClaimPendingActionRequest request,
            CancellationToken cancellationToken = default);
    }
}
