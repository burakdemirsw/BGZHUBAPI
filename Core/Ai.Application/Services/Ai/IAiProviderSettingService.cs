using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiProviderSetting;

namespace Ai.Application.Services
{
    /// <summary>
    /// Sağlayıcı bazlı ayar tanımları (AiProviderSettingDefinitions) ve değerleri (AiProviderSettings).
    /// </summary>
    public interface IAiProviderSettingService
    {
        /// <summary>
        /// Sağlayıcının ayar tanımlarını SortOrder sırasıyla döner.
        /// </summary>
        Task<List<AiProviderSettingDefinitionResponse>> GetDefinitionsAsync(Guid aiProviderId);

        /// <summary>
        /// Sağlayıcıya yeni ayar tanımı ekler; Key sağlayıcı içinde tekil olmalıdır.
        /// </summary>
        Task<AiProviderSettingDefinitionResponse> CreateDefinitionAsync(CreateAiProviderSettingDefinitionRequest request);

        /// <summary>
        /// Ayar tanımını günceller.
        /// </summary>
        Task UpdateDefinitionAsync(Guid id, UpdateAiProviderSettingDefinitionRequest request);

        /// <summary>
        /// Ayar tanımını ve ona bağlı değerleri siler.
        /// </summary>
        Task DeleteDefinitionAsync(Guid id);

        /// <summary>
        /// Sağlayıcının ayar değerlerini tanım sırasıyla döner.
        /// </summary>
        Task<List<AiProviderSettingResponse>> GetByProviderIdAsync(Guid aiProviderId);

        /// <summary>
        /// Ayar değerini id ile döner.
        /// </summary>
        Task<AiProviderSettingResponse> GetByIdAsync(Guid id);

        /// <summary>
        /// Sağlayıcıya ayar değeri ekler; tanım aynı sağlayıcıya ait olmalı ve her tanım için tek değer olabilir.
        /// </summary>
        Task<AiProviderSettingResponse> CreateAsync(CreateAiProviderSettingRequest request);

        /// <summary>
        /// Ayar değerini günceller.
        /// </summary>
        Task UpdateAsync(Guid id, UpdateAiProviderSettingRequest request);

        /// <summary>
        /// Ayar değerini siler.
        /// </summary>
        Task DeleteAsync(Guid id);
    }
}
