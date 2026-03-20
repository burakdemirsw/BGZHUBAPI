using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Order;
using Domain.Entities;

namespace Application.Services
{
    public interface IOrderService
    {
        Task<IEnumerable<Order>> GetAllAsync();
        Task<Order?> GetByIdAsync(Guid id);
        Task<IEnumerable<Order>> GetByIntegrationUserIdAsync(Guid integrationUserId);
        Task<IEnumerable<Order>> GetByCompanyIdAsync(Guid companyId);
        Task<PagedResult<OrderWithCustomerResponse>> GetByCompanyIdPagedAsync(Guid companyId, OrderFilterRequest filter);
        Task<IEnumerable<Order>> GetByUserIdAsync(Guid userId);
        Task<IEnumerable<Order>> GetByCustomerIdAsync(Guid customerId);
        Task<IEnumerable<Order>> GetByStatusAsync(Guid statusId);
        Task<Order> CreateAsync(Order entity);
        Task<Order> UpdateAsync(Order entity);
        Task DeleteAsync(Guid id);
    }
}
