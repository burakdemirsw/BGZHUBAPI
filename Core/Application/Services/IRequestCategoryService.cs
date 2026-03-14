using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.RequestCategory;

namespace Application.Services
{
    /// <summary>
    /// Talep kategorisi CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IRequestCategoryService
    {
        Task<List<RequestCategoryResponse>> GetAllAsync();
        Task<RequestCategoryResponse> GetByIdAsync(Guid id);
        Task<RequestCategoryResponse> CreateAsync(CreateRequestCategoryRequest request);
        Task UpdateAsync(Guid id, UpdateRequestCategoryRequest request);
        Task DeleteAsync(Guid id);
    }
}
