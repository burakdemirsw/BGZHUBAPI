using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.AwsS3Setting;

namespace Application.Services.Settings
{
    /// <summary>
    /// AWS S3 ayarları CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IAwsS3SettingService
    {
        Task<List<AwsS3SettingResponse>> GetAllAsync();
        Task<AwsS3SettingResponse> GetByIdAsync(Guid id);
        Task<AwsS3SettingResponse> CreateAsync(CreateAwsS3SettingRequest request);
        Task UpdateAsync(Guid id, UpdateAwsS3SettingRequest request);
        Task DeleteAsync(Guid id);
    }
}
