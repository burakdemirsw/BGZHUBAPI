using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.App;

namespace Application.Services
{
    /// <summary>
    /// Application ve ApplicationUser işlemleri için birleşik servis arayüzü.
    /// </summary>
    public interface IAppService
    {
        // Application
        Task<List<ApplicationResponse>> GetAllApplicationsAsync();
        Task<ApplicationResponse> GetApplicationByIdAsync(Guid id);
        Task<ApplicationResponse> CreateApplicationAsync(CreateApplicationRequest request);
        Task UpdateApplicationAsync(Guid id, UpdateApplicationRequest request);
        Task DeleteApplicationAsync(Guid id);

        // ApplicationUser
        Task<List<ApplicationUserResponse>> GetAllApplicationUsersAsync();
        Task<ApplicationUserResponse> GetApplicationUserByIdAsync(Guid id);
        Task<List<ApplicationUserResponse>> GetApplicationUsersByApplicationIdAsync(Guid applicationId);
        Task<List<ApplicationUserResponse>> GetApplicationUsersByUserIdAsync(Guid userId);
        Task<ApplicationUserResponse> CreateApplicationUserAsync(CreateApplicationUserRequest request);
        Task UpdateApplicationUserAsync(Guid id, UpdateApplicationUserRequest request);
        Task DeleteApplicationUserAsync(Guid id);

        // ApplicationProperty
        Task<List<ApplicationPropertyResponse>> GetAllApplicationPropertiesAsync();
        Task<ApplicationPropertyResponse> GetApplicationPropertyByIdAsync(Guid id);
        Task<List<ApplicationPropertyResponse>> GetApplicationPropertiesByApplicationIdAsync(Guid applicationId);
        Task<List<ApplicationPropertyResponse>> GetApplicationPropertiesByUserIdAsync(Guid userId);
        Task<ApplicationPropertyResponse> CreateApplicationPropertyAsync(CreateApplicationPropertyRequest request);
        Task UpdateApplicationPropertyAsync(Guid id, UpdateApplicationPropertyRequest request);
        Task DeleteApplicationPropertyAsync(Guid id);
    }
}
