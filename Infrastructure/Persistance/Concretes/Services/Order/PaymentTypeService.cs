using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class PaymentTypeService : IPaymentTypeService
    {
        private readonly IPaymentTypeRepository _repository;

        public PaymentTypeService(IPaymentTypeRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<PaymentType>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false).ToListAsync();
        }

        public async Task<PaymentType?> GetByIdAsync(Guid id)
        {
            return await _repository.GetSingleAsync(x => x.Id == id);
        }

        public async Task<PaymentType> CreateAsync(PaymentType entity)
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedDate = DateTime.UtcNow;
            entity.UpdatedDate = DateTime.UtcNow;
            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<PaymentType> UpdateAsync(PaymentType entity)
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
