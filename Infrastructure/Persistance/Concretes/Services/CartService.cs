using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class CartService : ICartService
    {
        private readonly ICartRepository _repository;

        public CartService(ICartRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<Cart>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false)
                .Include(c => c.CartItems)
                .ToListAsync();
        }

        public async Task<Cart?> GetByIdAsync(Guid id)
        {
            return await _repository.GetWhere(x => x.Id == id, tracking: false)
                .Include(c => c.CartItems)
                .FirstOrDefaultAsync();
        }

        public async Task<Cart?> GetByUserIdAsync(Guid userId)
        {
            return await _repository.GetWhere(x => x.UserId == userId && !x.IsBlocked, tracking: false)
                .Include(c => c.CartItems)
                .FirstOrDefaultAsync();
        }

        public async Task<Cart?> GetByCustomerIdAsync(Guid customerId)
        {
            return await _repository.GetWhere(x => x.CustomerId == customerId && !x.IsBlocked, tracking: false)
                .Include(c => c.CartItems)
                .FirstOrDefaultAsync();
        }

        public async Task<Cart> CreateAsync(Cart entity)
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedDate = DateTime.UtcNow;
            entity.UpdatedDate = DateTime.UtcNow;
            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<Cart> UpdateAsync(Cart entity)
        {
            entity.UpdatedDate = DateTime.UtcNow;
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
    }
}
