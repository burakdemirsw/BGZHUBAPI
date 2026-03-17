using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface IOrderService
    {
        Task<IEnumerable<Order>> GetAllAsync();
        Task<Order?> GetByIdAsync(Guid id);
        Task<Order?> GetByOrderNoAsync(string orderNo);
        Task<IEnumerable<Order>> GetByUserIdAsync(Guid userId);
        Task<IEnumerable<Order>> GetByCustomerIdAsync(Guid customerId);
        Task<IEnumerable<Order>> GetByStatusAsync(Guid statusId);
        Task<Order> CreateAsync(Order entity);
        Task<Order> UpdateAsync(Order entity);
        Task DeleteAsync(Guid id);
        Task<string> GenerateOrderNoAsync();
    }
}
