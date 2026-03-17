using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface ICartService
    {
        Task<IEnumerable<Cart>> GetAllAsync();
        Task<Cart?> GetByIdAsync(Guid id);
        Task<Cart?> GetByUserIdAsync(Guid userId);
        Task<Cart?> GetByCustomerIdAsync(Guid customerId);
        Task<Cart> CreateAsync(Cart entity);
        Task<Cart> UpdateAsync(Cart entity);
        Task DeleteAsync(Guid id);
    }
}
