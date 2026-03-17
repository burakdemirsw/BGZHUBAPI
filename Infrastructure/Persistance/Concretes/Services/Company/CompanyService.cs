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
    public class CompanyService : ICompanyService
    {
        private readonly ICompanyRepository _repository;

        public CompanyService(ICompanyRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<Company>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false)
                .Include(c => c.Country)
                .Include(c => c.City)
                .Include(c => c.District)
                .ToListAsync();
        }

        public async Task<Company?> GetByIdAsync(Guid id)
        {
            return await _repository.GetWhere(x => x.Id == id, tracking: false)
                .Include(c => c.Country)
                .Include(c => c.City)
                .Include(c => c.District)
                .FirstOrDefaultAsync();
        }

        public async Task<Company?> GetByTaxNumberAsync(string taxNumber)
        {
            return await _repository.GetWhere(x => x.TaxNumber == taxNumber, tracking: false)
                .Include(c => c.Country)
                .Include(c => c.City)
                .Include(c => c.District)
                .FirstOrDefaultAsync();
        }

        public async Task<Company> CreateAsync(Company entity)
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedDate = DateTime.UtcNow;
            entity.UpdatedDate = DateTime.UtcNow;
            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<Company> UpdateAsync(Company entity)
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
