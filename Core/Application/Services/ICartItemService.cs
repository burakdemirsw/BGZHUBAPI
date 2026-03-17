using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface ICartItemService
    {
        Task<IEnumerable<CartItem>> GetAllAsync();
        Task<CartItem?> GetByIdAsync(Guid id);
        Task<IEnumerable<CartItem>> GetByCartIdAsync(Guid cartId);
        Task<CartItem> CreateAsync(CartItem entity);
        Task<CartItem> UpdateAsync(CartItem entity);
        Task DeleteAsync(Guid id);
        Task DeleteByCartIdAsync(Guid cartId);
    }
}
