using System;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.SubscriptionPayment;

namespace Application.Services
{
    public interface ISubscriptionPaymentService
    {
        Task<PagedResult<SubscriptionPaymentResponse>> GetPagedAsync(PaginationRequest request);
        Task<SubscriptionPaymentResponse> GetByIdAsync(Guid id);
        Task<SubscriptionPaymentResponse> CreateAsync(CreateSubscriptionPaymentRequest request);
        Task DeleteAsync(Guid id);
    }
}
