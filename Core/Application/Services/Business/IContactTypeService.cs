using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.ContactType;

namespace Application.Services
{
    public interface IContactTypeService
    {
        Task<List<ContactTypeResponse>> GetAllAsync();
        Task<ContactTypeResponse> GetByIdAsync(Guid id);
        Task<ContactTypeResponse> CreateAsync(CreateContactTypeRequest request);
        Task UpdateAsync(Guid id, UpdateContactTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
