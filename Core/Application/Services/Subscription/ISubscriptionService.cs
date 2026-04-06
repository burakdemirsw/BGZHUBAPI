using System;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Subscription;

namespace Application.Services
{
    public interface ISubscriptionService
    {
        Task<PagedResult<SubscriptionResponse>> GetPagedAsync(PaginationRequest request);
        Task<SubscriptionResponse> GetByIdAsync(Guid id);
        Task<SubscriptionResponse?> GetActiveByCompanyIdAsync(Guid companyId);
        Task<SubscriptionResponse> CreateAsync(CreateSubscriptionRequest request);
        Task UpdateAsync(Guid id, UpdateSubscriptionRequest request);
        Task CancelAsync(Guid id, Guid cancelledUserId);
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Mevcut aboneliği iptal edip yeni plana geçiş yapar.
        /// Eski abonelikteki kalan mesaj hakkı (RemainMessageCount) yeni aboneliğe aktarılır.
        /// </summary>
        Task<SubscriptionResponse> ChangeSubscriptionAsync(ChangeSubscriptionRequest request);

        /// <summary>
        /// Firma'nın aktif aboneliğini; plan bilgisi, mesaj sayaçları,
        /// ödeme geçmişi ve dönemsel kullanım istatistikleriyle birlikte döner.
        /// </summary>
        Task<CompanySubscriptionDetailResponse> GetCompanySubscriptionDetailAsync(Guid companyId);
    }
}
