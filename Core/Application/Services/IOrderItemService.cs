using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface IOrderItemService
    {
        Task<IEnumerable<OrderItem>> GetAllAsync();
        Task<OrderItem?> GetByIdAsync(Guid id);
        Task<IEnumerable<OrderItem>> GetByOrderIdAsync(Guid orderId);
        Task<OrderItem> CreateAsync(OrderItem entity);
        Task<OrderItem> UpdateAsync(OrderItem entity);
        Task DeleteAsync(Guid id);
    }
}
