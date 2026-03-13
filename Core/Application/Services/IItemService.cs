using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Item;

namespace Application.Services
{
    /// <summary>
    /// Item CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IItemService
    {
        Task<List<ItemResponse>> GetAllAsync();
        Task<ItemResponse> GetByIdAsync(Guid id);
        Task<List<ItemResponse>> GetByApplicationIdAsync(Guid applicationId);
        Task<ItemResponse> CreateAsync(CreateItemRequest request);
        Task UpdateAsync(Guid id, UpdateItemRequest request);
        Task DeleteAsync(Guid id);
    }
}
