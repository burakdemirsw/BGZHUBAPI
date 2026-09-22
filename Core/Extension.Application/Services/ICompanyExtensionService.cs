using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Company;
using Extension.Application.DTOs.Company;

namespace Extension.Application.Services
{
    public interface ICompanyExtensionService
    {
        Task<List<ExtensionCategoryResponse>> GetCategoriesAsync();
        Task<ExtensionCategoryResponse> CreateCategoryAsync(CreateExtensionCategoryRequest request);
        Task UpdateCategoryAsync(Guid id, UpdateExtensionCategoryRequest request);
        Task DeleteCategoryAsync(Guid id);

        Task<List<ExtensionDefinitionResponse>> GetDefinitionsAsync();
        Task<ExtensionDefinitionResponse> CreateDefinitionAsync(CreateExtensionDefinitionRequest request);
        Task UpdateDefinitionAsync(Guid id, UpdateExtensionDefinitionRequest request);
        Task DeleteDefinitionAsync(Guid id);

        Task<List<CompanyExtensionResponse>> GetCompanyExtensionsAsync(Guid companyId);
        Task<CompanyExtensionResponse> CreateCompanyExtensionAsync(CreateCompanyExtensionRequest request);
        Task UpdateCompanyExtensionAsync(Guid id, UpdateCompanyExtensionRequest request);
        Task DeleteCompanyExtensionAsync(Guid id);

        Task<List<CompanyExtensionSettingResponse>> GetSettingsAsync(Guid companyId, Guid extensionId);
        Task<CompanyExtensionSettingResponse> CreateSettingAsync(CreateCompanyExtensionSettingRequest request);
        Task UpdateSettingAsync(Guid id, UpdateCompanyExtensionSettingRequest request);
        Task DeleteSettingAsync(Guid id);

        /// <summary>Ayar alanı kategorileri (Bağlantı Bilgileri, Otomasyon ...); tüm extension'lar için ortaktır.</summary>
        Task<List<ExtensionSettingCategoryResponse>> GetSettingCategoriesAsync();
        Task<ExtensionSettingCategoryResponse> CreateSettingCategoryAsync(CreateExtensionSettingCategoryRequest request);
        Task UpdateSettingCategoryAsync(Guid id, UpdateExtensionSettingCategoryRequest request);
        Task DeleteSettingCategoryAsync(Guid id);

        /// <summary>Extension'ın ayar alanları; kategori sırasına, sonra alan sırasına göre.</summary>
        Task<List<ExtensionSettingDefinitionResponse>> GetSettingDefinitionsAsync(Guid extensionId);
        Task<ExtensionSettingDefinitionResponse> CreateSettingDefinitionAsync(CreateExtensionSettingDefinitionRequest request);
        Task UpdateSettingDefinitionAsync(Guid id, UpdateExtensionSettingDefinitionRequest request);
        Task DeleteSettingDefinitionAsync(Guid id);
    }
}
