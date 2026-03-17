using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class OrderStatusService : IOrderStatusService
    {
        private readonly IOrderStatusRepository _repository;

        public OrderStatusService(IOrderStatusRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<OrderStatus>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false).ToListAsync();
        }

        public async Task<OrderStatus?> GetByIdAsync(Guid id)
        {
            return await _repository.GetSingleAsync(x => x.Id == id);
        }

        public async Task<OrderStatus> CreateAsync(OrderStatus entity)
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedDate = DateTime.UtcNow;
            entity.UpdatedDate = DateTime.UtcNow;
            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<OrderStatus> UpdateAsync(OrderStatus entity)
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
