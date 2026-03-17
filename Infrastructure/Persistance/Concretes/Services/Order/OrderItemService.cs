using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class OrderItemService : IOrderItemService
    {
        private readonly IOrderItemRepository _repository;

        public OrderItemService(IOrderItemRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<OrderItem>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false)
                .Include(oi => oi.Product)
                .ToListAsync();
        }

        public async Task<OrderItem?> GetByIdAsync(Guid id)
        {
            return await _repository.GetWhere(x => x.Id == id, tracking: false)
                .Include(oi => oi.Product)
                .FirstOrDefaultAsync();
        }

        public async Task<IEnumerable<OrderItem>> GetByOrderIdAsync(Guid orderId)
        {
            return await _repository.GetWhere(x => x.OrderId == orderId, tracking: false)
                .Include(oi => oi.Product)
                .ToListAsync();
        }

        public async Task<OrderItem> CreateAsync(OrderItem entity)
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedDate = DateTime.UtcNow;
            entity.UpdatedDate = DateTime.UtcNow;

            // Hesaplamalar
            entity.DiscountTotal = entity.UnitPrice * entity.Quantity * (entity.DiscountRate / 100);
            var subtotal = (entity.UnitPrice * entity.Quantity) - entity.DiscountTotal;
            entity.TaxTotal = subtotal * (entity.TaxRate / 100);
            entity.TotalPrice = subtotal + entity.TaxTotal;

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<OrderItem> UpdateAsync(OrderItem entity)
        {
            entity.UpdatedDate = DateTime.UtcNow;

            // Hesaplamalar
            entity.DiscountTotal = entity.UnitPrice * entity.Quantity * (entity.DiscountRate / 100);
            var subtotal = (entity.UnitPrice * entity.Quantity) - entity.DiscountTotal;
            entity.TaxTotal = subtotal * (entity.TaxRate / 100);
            entity.TotalPrice = subtotal + entity.TaxTotal;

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
