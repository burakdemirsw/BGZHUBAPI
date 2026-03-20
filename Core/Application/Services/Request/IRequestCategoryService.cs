using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.RequestCategory;

namespace Application.Services
{
    /// <summary>
    /// Talep kategorisi CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IRequestCategoryService
    {
        Task<PagedResult<RequestCategoryResponse>> GetPagedAsync(PaginationRequest request);
        Task<RequestCategoryResponse> GetByIdAsync(Guid id);
        Task<RequestCategoryResponse> CreateAsync(CreateRequestCategoryRequest request);
        Task UpdateAsync(Guid id, UpdateRequestCategoryRequest request);
        Task DeleteAsync(Guid id);
    }
}
