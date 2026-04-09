using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.QdrantSetting;

namespace Application.Services.Settings
{
    /// <summary>
    /// Qdrant ayarları CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IQdrantSettingService
    {
        Task<List<QdrantSettingResponse>> GetAllAsync();
        Task<QdrantSettingResponse> GetByIdAsync(Guid id);
        Task<QdrantSettingResponse> CreateAsync(CreateQdrantSettingRequest request);
        Task UpdateAsync(Guid id, UpdateQdrantSettingRequest request);
        Task DeleteAsync(Guid id);
    }
}
