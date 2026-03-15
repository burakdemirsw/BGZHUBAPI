using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Product;

namespace Application.Services
{
    public interface IProductService
    {
        Task<PagedResult<ProductResponse>> GetAllAsync(ProductFilterRequest filter);
        Task<ProductResponse> GetByIdAsync(Guid id);
        Task<ProductResponse> GetByProductCodeAsync(string productCode);
        Task<List<ProductResponse>> GetByIntegrationIdAsync(Guid integrationId);
        Task<ProductResponse> CreateAsync(CreateProductRequest request);
        Task UpdateAsync(Guid id, UpdateProductRequest request);
        Task DeleteAsync(Guid id);
    }
}
