using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.CloudinarySetting;

namespace Application.Services.Settings
{
    /// <summary>
    /// Cloudinary ayarları CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface ICloudinarySettingService
    {
        Task<List<CloudinarySettingResponse>> GetAllAsync();
        Task<CloudinarySettingResponse> GetByIdAsync(Guid id);
        Task<CloudinarySettingResponse> CreateAsync(CreateCloudinarySettingRequest request);
        Task UpdateAsync(Guid id, UpdateCloudinarySettingRequest request);
        Task DeleteAsync(Guid id);
    }
}
