using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.MailSetting;

namespace Application.Services
{
    /// <summary>
    /// Mail ayarları CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IMailSettingService
    {
        Task<List<MailSettingResponse>> GetAllAsync();
        Task<MailSettingResponse> GetByIdAsync(Guid id);
        Task<List<MailSettingResponse>> GetByApplicationIdAsync(Guid applicationId);
        Task<MailSettingResponse> CreateAsync(CreateMailSettingRequest request);
        Task UpdateAsync(Guid id, UpdateMailSettingRequest request);
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Belirtilen mail ayarı üzerinden mail gönderir.
        /// </summary>
        Task<SendMailResponse> SendMailAsync(SendMailRequest request);
    }
}
