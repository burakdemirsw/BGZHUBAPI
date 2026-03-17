using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface IOrderPaymentService
    {
        Task<IEnumerable<OrderPayment>> GetAllAsync();
        Task<OrderPayment?> GetByIdAsync(Guid id);
        Task<IEnumerable<OrderPayment>> GetByOrderIdAsync(Guid orderId);
        Task<OrderPayment> CreateAsync(OrderPayment entity);
        Task<OrderPayment> UpdateAsync(OrderPayment entity);
        Task DeleteAsync(Guid id);
    }
}
