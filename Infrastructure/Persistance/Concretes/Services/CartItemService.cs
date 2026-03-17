using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class CartItemService : ICartItemService
    {
        private readonly ICartItemRepository _repository;

        public CartItemService(ICartItemRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<CartItem>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false)
                .Include(ci => ci.Product)
                .ToListAsync();
        }

        public async Task<CartItem?> GetByIdAsync(Guid id)
        {
            return await _repository.GetWhere(x => x.Id == id, tracking: false)
                .Include(ci => ci.Product)
                .FirstOrDefaultAsync();
        }

        public async Task<IEnumerable<CartItem>> GetByCartIdAsync(Guid cartId)
        {
            return await _repository.GetWhere(x => x.CartId == cartId, tracking: false)
                .Include(ci => ci.Product)
                .ToListAsync();
        }

        public async Task<CartItem> CreateAsync(CartItem entity)
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedDate = DateTime.UtcNow;
            entity.UpdatedDate = DateTime.UtcNow;
            entity.TotalPrice = entity.UnitPrice * entity.Quantity;
            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<CartItem> UpdateAsync(CartItem entity)
        {
            entity.UpdatedDate = DateTime.UtcNow;
            entity.TotalPrice = entity.UnitPrice * entity.Quantity;
            _repository.Update(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetSingleAsync(x => x.Id == id);
            if (entity != null)
            {
                _repository.Remove(entity);
                await _repository.SaveChangesAsync();
            }
        }

        public async Task DeleteByCartIdAsync(Guid cartId)
        {
            var items = await _repository.GetWhere(x => x.CartId == cartId).ToListAsync();
            foreach (var item in items)
            {
                _repository.Remove(item);
            }
            await _repository.SaveChangesAsync();
        }
    }
}
