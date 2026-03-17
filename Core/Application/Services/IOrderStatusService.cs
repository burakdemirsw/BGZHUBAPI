using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface IOrderStatusService
    {
        Task<IEnumerable<OrderStatus>> GetAllAsync();
        Task<OrderStatus?> GetByIdAsync(Guid id);
        Task<OrderStatus> CreateAsync(OrderStatus entity);
        Task<OrderStatus> UpdateAsync(OrderStatus entity);
        Task DeleteAsync(Guid id);
    }
}
