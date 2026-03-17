using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class PaymentStatusService : IPaymentStatusService
    {
        private readonly IPaymentStatusRepository _repository;

        public PaymentStatusService(IPaymentStatusRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<PaymentStatus>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false).ToListAsync();
        }

        public async Task<PaymentStatus?> GetByIdAsync(Guid id)
        {
            return await _repository.GetSingleAsync(x => x.Id == id);
        }

        public async Task<PaymentStatus> CreateAsync(PaymentStatus entity)
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedDate = DateTime.UtcNow;
            entity.UpdatedDate = DateTime.UtcNow;
            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<PaymentStatus> UpdateAsync(PaymentStatus entity)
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
