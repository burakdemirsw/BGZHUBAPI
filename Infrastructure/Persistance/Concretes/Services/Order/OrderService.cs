using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _repository;

        public OrderService(IOrderRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<Order>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.PaymentType)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<Order?> GetByIdAsync(Guid id)
        {
            return await _repository.GetWhere(x => x.Id == id, tracking: false)
                .Include(o => o.Integration)
                .Include(o => o.Company)
                .Include(o => o.OrderStatus)
                .Include(o => o.PaymentType)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.OrderPayments)
                .Include(o => o.Address)
                .Include(o => o.Customer)
                .FirstOrDefaultAsync();
        }

        public async Task<IEnumerable<Order>> GetByIntegrationIdAsync(Guid integrationId)
        {
            return await _repository.GetWhere(x => x.IntegrationId == integrationId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<IEnumerable<Order>> GetByCompanyIdAsync(Guid companyId)
        {
            return await _repository.GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<IEnumerable<Order>> GetByUserIdAsync(Guid userId)
        {
            return await _repository.GetWhere(x => x.UserId == userId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<IEnumerable<Order>> GetByCustomerIdAsync(Guid customerId)
        {
            return await _repository.GetWhere(x => x.CustomerId == customerId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<IEnumerable<Order>> GetByStatusAsync(Guid statusId)
        {
            return await _repository.GetWhere(x => x.OrderStatusId == statusId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<Order> CreateAsync(Order entity)
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedDate = DateTime.UtcNow;
            entity.UpdatedDate = DateTime.UtcNow;
            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<Order> UpdateAsync(Order entity)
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
