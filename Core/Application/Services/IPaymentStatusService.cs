using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface IPaymentStatusService
    {
        Task<IEnumerable<PaymentStatus>> GetAllAsync();
        Task<PaymentStatus?> GetByIdAsync(Guid id);
        Task<PaymentStatus> CreateAsync(PaymentStatus entity);
        Task<PaymentStatus> UpdateAsync(PaymentStatus entity);
        Task DeleteAsync(Guid id);
    }
}
