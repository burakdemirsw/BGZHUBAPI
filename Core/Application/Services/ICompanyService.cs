using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface ICompanyService
    {
        Task<IEnumerable<Company>> GetAllAsync();
        Task<Company?> GetByIdAsync(Guid id);
        Task<Company?> GetByTaxNumberAsync(string taxNumber);
        Task<Company> CreateAsync(Company entity);
        Task<Company> UpdateAsync(Company entity);
        Task DeleteAsync(Guid id);
    }
}
