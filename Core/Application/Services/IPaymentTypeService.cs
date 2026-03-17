using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface IPaymentTypeService
    {
        Task<IEnumerable<PaymentType>> GetAllAsync();
        Task<PaymentType?> GetByIdAsync(Guid id);
        Task<PaymentType> CreateAsync(PaymentType entity);
        Task<PaymentType> UpdateAsync(PaymentType entity);
        Task DeleteAsync(Guid id);
    }
}
