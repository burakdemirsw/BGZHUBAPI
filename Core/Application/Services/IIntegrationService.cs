using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Integration;

namespace Application.Services
{
    /// <summary>
    /// Application ve ApplicationUser işlemleri için birleşik servis arayüzü.
    /// </summary>
    public interface IIntegrationService
    {
        // Application
        Task<List<IntegrationResponse>> GetAllIntegrationsAsync();
        Task<IntegrationResponse> GetIntegrationByIdAsync(Guid id);
        Task<IntegrationResponse> CreateIntegrationAsync(CreateIntegrationRequest request);
        Task UpdateIntegrationAsync(Guid id, UpdateIntegrationRequest request);
        Task DeleteIntegrationAsync(Guid id);

        // ApplicationUser
        Task<List<IntegrationUserResponse>> GetAllIntegrationUsersAsync();
        Task<IntegrationUserResponse> GetIntegrationUserByIdAsync(Guid id);
        Task<List<IntegrationUserResponse>> GetIntegrationUsersByIntegrationIdAsync(Guid IntegrationId);
        Task<List<IntegrationUserResponse>> GetIntegrationUsersByUserIdAsync(Guid userId);
        Task<IntegrationUserResponse> CreateIntegrationUserAsync(CreateIntegrationUserRequest request);
        Task UpdateIntegrationUserAsync(Guid id, UpdateIntegrationUserRequest request);
        Task DeleteIntegrationUserAsync(Guid id);

        // ApplicationProperty
        Task<List<IntegrationPropertyResponse>> GetAllIntegrationPropertiesAsync();
        Task<IntegrationPropertyResponse> GetIntegrationPropertyByIdAsync(Guid id);
        Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByIntegrationIdAsync(Guid IntegrationId);
        Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByUserIdAsync(Guid userId);
        Task<IntegrationPropertyResponse> CreateIntegrationPropertyAsync(CreateIntegrationPropertyRequest request);
        Task UpdateIntegrationPropertyAsync(Guid id, UpdateIntegrationPropertyRequest request);
        Task DeleteIntegrationPropertyAsync(Guid id);
    }
}
