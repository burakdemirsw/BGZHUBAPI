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
    public class OrderPaymentService : IOrderPaymentService
    {
        private readonly IOrderPaymentRepository _repository;

        public OrderPaymentService(IOrderPaymentRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<OrderPayment>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false)
                .Include(op => op.PaymentType)
                .Include(op => op.PaymentStatus)
                .ToListAsync();
        }

        public async Task<OrderPayment?> GetByIdAsync(Guid id)
        {
            return await _repository.GetWhere(x => x.Id == id, tracking: false)
                .Include(op => op.PaymentType)
                .Include(op => op.PaymentStatus)
                .FirstOrDefaultAsync();
        }

        public async Task<IEnumerable<OrderPayment>> GetByOrderIdAsync(Guid orderId)
        {
            return await _repository.GetWhere(x => x.OrderId == orderId, tracking: false)
                .Include(op => op.PaymentType)
                .Include(op => op.PaymentStatus)
                .OrderByDescending(op => op.PaymentDate)
                .ToListAsync();
        }

        public async Task<OrderPayment> CreateAsync(OrderPayment entity)
        {
            entity.Id = Guid.NewGuid();
            entity.PaymentDate = DateTime.UtcNow;
            entity.CreatedDate = DateTime.UtcNow;
            entity.UpdatedDate = DateTime.UtcNow;
            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<OrderPayment> UpdateAsync(OrderPayment entity)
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
