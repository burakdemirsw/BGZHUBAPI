using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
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
        Task<PagedResult<IntegrationDetailResponse>> GetIntegrationsPagedAsync(PaginationRequest request);
        Task<IntegrationResponse> GetIntegrationByIdAsync(Guid id);
        Task<IntegrationResponse> CreateIntegrationAsync(CreateIntegrationRequest request);
        Task UpdateIntegrationAsync(Guid id, UpdateIntegrationRequest request);
        Task DeleteIntegrationAsync(Guid id);

        // ApplicationUser
        Task<List<IntegrationUserResponse>> GetAllIntegrationUsersAsync();
        Task<PagedResult<IntegrationUserDetailResponse>> GetIntegrationUsersPagedAsync(PaginationRequest request);
        Task<IntegrationUserResponse> GetIntegrationUserByIdAsync(Guid id);
        Task<List<IntegrationUserResponse>> GetIntegrationUsersByIntegrationIdAsync(Guid IntegrationId);
        Task<List<IntegrationUserResponse>> GetIntegrationUsersByUserIdAsync(Guid userId);
        Task<List<IntegrationUserSummaryResponse>> GetIntegrationUsersByCompanyIdAsync(Guid companyId);
        Task<IntegrationUserResponse> CreateIntegrationUserAsync(CreateIntegrationUserRequest request);
        Task UpdateIntegrationUserAsync(Guid id, UpdateIntegrationUserRequest request);
        Task DeleteIntegrationUserAsync(Guid id);

        /// <summary>
        /// IntegrationUser ve ilişkili IntegrationProperties ile UserIntegrationUserSocialMediaAccounts kayıtlarını toplu siler.
        /// </summary>
        Task DeleteIntegrationUserWithRelationsAsync(DeleteIntegrationUserWithRelationsRequest request);

        // ApplicationProperty
        Task<List<IntegrationPropertyResponse>> GetAllIntegrationPropertiesAsync();
        Task<PagedResult<IntegrationPropertyResponse>> GetIntegrationPropertiesPagedAsync(PaginationRequest request);
        Task<PagedResult<IntegrationPropertyResponse>> GetIntegrationPropertiesByIntegrationUserPagedAsync(Guid integrationUserId, PaginationRequest request);
        Task<IntegrationPropertyResponse> GetIntegrationPropertyByIdAsync(Guid id);
        Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByIntegrationUserIdAsync(Guid integrationUserId);
        Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByUserIdAsync(Guid userId);
        Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByCompanyIdAsync(Guid companyId);
        Task<IntegrationPropertyResponse> CreateIntegrationPropertyAsync(CreateIntegrationPropertyRequest request);
        Task UpdateIntegrationPropertyAsync(Guid id, UpdateIntegrationPropertyRequest request);
        Task DeleteIntegrationPropertyAsync(Guid id);

        // Ticimax Bağlantı
        Task<ConnectTicimaxResponse> ConnectTicimaxAsync(ConnectTicimaxRequest request);

        /// <summary>
        /// Mevcut Ticimax bağlantı bilgilerini günceller (IntegrationUserId ve IntegrationId ile eşleşen kayıtlar).
        /// UpdateTicimaxRequest içindeki XmlUrl, WebServisKodu, Site ve kargoId değerleri IntegrationProperties üzerinde güncellenecektir.
        /// </summary>
        Task UpdateTicimaxAsync(UpdateTicimaxRequest request);

        // Trendyol Bağlantı
        /// <summary>
        /// Trendyol entegrasyonu için IntegrationUser, UserSocialMediaAccount, UserIntegrationUserSocialMediaAccount
        /// ve IntegrationProperties (SupplierId, ApiKey, ApiSecret) oluşturur.
        /// </summary>
        Task<ConnectTrendyolResponse> ConnectTrendyolAsync(ConnectTrendyolRequest request);
    }
}
