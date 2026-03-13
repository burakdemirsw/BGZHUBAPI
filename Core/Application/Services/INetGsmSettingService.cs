using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.NetGsmSetting;

namespace Application.Services
{
    /// <summary>
    /// NetGSM ayarları CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface INetGsmSettingService
    {
        Task<List<NetGsmSettingResponse>> GetAllAsync();
        Task<NetGsmSettingResponse> GetByIdAsync(Guid id);
        Task<List<NetGsmSettingResponse>> GetByApplicationIdAsync(Guid IntegrationId);
        Task<NetGsmSettingResponse> CreateAsync(CreateNetGsmSettingRequest request);
        Task UpdateAsync(Guid id, UpdateNetGsmSettingRequest request);
        Task DeleteAsync(Guid id);
    }
}
